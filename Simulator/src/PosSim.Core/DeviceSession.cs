using System.Collections.Concurrent;

namespace PosSim.Core;

/// <summary>Cihazın işlem durumu — ekranda ve POS tarafında gösterilen faz.</summary>
public enum SessionState
{
    Idle,
    WaitingPayment,
    NoteRejected,
    Counting,
    Dispensing,
    Refunding,
    Completed,
    Cancelled,
    Error,
}

/// <summary>İşlemin nihai sonucu.</summary>
public enum TransactionOutcome
{
    Completed,
    Cancelled,
    Error,
}

/// <summary>
/// Müşterinin para atma davranışı. ZVT simülatöründeki karar modlarının
/// (manuel / otomatik / rastgele) nakit cihazı karşılığı.
/// </summary>
public enum DecisionMode
{
    /// <summary>Parayı simülatör ekranındaki kupür tuşlarıyla operatör atar.</summary>
    Manual,

    /// <summary>Müşteri tutarı karşılayacak parayı kendiliğinden atar.</summary>
    Auto,

    /// <summary>Rastgele kupürlerle, rastgele gecikmelerle atılır.</summary>
    Random,
}

/// <summary>Arıza senaryoları — ZVT simülatöründeki "Störszenarien" karşılığı.</summary>
public sealed class FaultSettings
{
    /// <summary>Kasada küçük kupür kalmasın: para üstü eksik verilir.</summary>
    public bool ChangeShortage { get; set; }

    /// <summary>İlk atılan banknot tanınmayıp geri verilsin.</summary>
    public bool RejectFirstNote { get; set; }

    /// <summary>Sayım sırasında cihaz sıkışsın (arıza).</summary>
    public bool DeviceError { get; set; }

    /// <summary>Oturum/token düşsün — protokol seviyesinde otomatik toparlanma görünür.</summary>
    public bool SessionDrop { get; set; }
}

/// <summary>Canlı protokol/olay günlüğü satırı.</summary>
public sealed record LogEntry(string Time, string Direction, string Text);

/// <summary>
/// Bir cihazın simülasyon oturumu: durum makinesi, envanter, arıza senaryoları
/// ve ekran metinleri. Protokol katmanı (CashDro/Glory/Cashmatic/Cashlogy)
/// buradaki durumu okur ve buraya işlem başlatır; görsel arayüz de aynı
/// durumu gösterir. Böylece ekranda görünen şeyle telden geçen şey aynıdır.
/// </summary>
public sealed class DeviceSession
{
    private readonly object _lock = new();
    private readonly List<long> _insertedPieces = [];
    private readonly ConcurrentQueue<LogEntry> _log = new();
    private readonly Random _random = new();

    private TaskCompletionSource<TransactionOutcome>? _completion;
    private CancellationTokenSource? _autoInsert;
    private bool _firstNoteRejected;

    public DeviceSession(DeviceKind kind)
    {
        Kind = kind;
        Inventory = CashInventory.CreateDefault();
        Reset();
    }

    public DeviceKind Kind { get; }
    public CashInventory Inventory { get; private set; }

    public SessionState State { get; private set; } = SessionState.Idle;
    public long Requested { get; private set; }
    public long Inserted { get; private set; }
    public ChangePlan Change { get; private set; } = ChangePlan.Empty;
    public string? TransactionId { get; private set; }

    /// <summary>Cihaz ekranının birinci (büyük) satırı.</summary>
    public string Line1 { get; private set; } = "Hazır";

    /// <summary>Cihaz ekranının alt açıklama satırı.</summary>
    public string Line2 { get; private set; } = "";

    /// <summary>Ekran tonu: normal / success / error.</summary>
    public string Tone { get; private set; } = "normal";

    /// <summary>İşlem sürüyor mu (ekranda akan noktalar).</summary>
    public bool Busy { get; private set; }

    public DecisionMode Mode { get; set; } = DecisionMode.Manual;
    public FaultSettings Faults { get; } = new();

    /// <summary>Adım başına milisaniye. 600 ms gerçek cihaz hızına yakındır.</summary>
    public int StepMs { get; set; } = 600;

    /// <summary>POS bağlı mı (protokol katmanı bildirir).</summary>
    public bool PosConnected { get; set; }

    public IReadOnlyCollection<LogEntry> Log => _log.ToArray();

    /// <summary>Durum her değiştiğinde tetiklenir — arayüz buradan beslenir.</summary>
    public event Action? Changed;

    /// <summary>Günlüğe satır eklendiğinde tetiklenir.</summary>
    public event Action<LogEntry>? Logged;

    // ---------------------------------------------------------------- günlük

    public void Write(string direction, string text)
    {
        var entry = new LogEntry(DateTime.Now.ToString("HH:mm:ss.fff"), direction, text);
        _log.Enqueue(entry);
        while (_log.Count > 300)
            _log.TryDequeue(out _);
        Logged?.Invoke(entry);
    }

    // ------------------------------------------------------------- işlem akışı

    /// <summary>
    /// Protokol katmanı ödeme başlattığında çağrılır. Dönen görev, işlem
    /// tamamlanana/iptal edilene kadar beklemede kalır — gerçek cihazda POS'un
    /// sonucu beklemesiyle aynı davranış.
    /// </summary>
    public Task<TransactionOutcome> StartPaymentAsync(long amountCents, string transactionId)
    {
        lock (_lock)
        {
            if (Faults.ChangeShortage)
                Inventory.DrainSmallDenominations();

            Requested = amountCents;
            Inserted = 0;
            Change = ChangePlan.Empty;
            TransactionId = transactionId;
            _insertedPieces.Clear();
            _firstNoteRejected = false;
            _completion = new TaskCompletionSource<TransactionOutcome>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            SetState(SessionState.WaitingPayment, "Lütfen parayı atınız",
                $"Tutar {Euro.Format(amountCents)}", "normal", busy: false);
        }

        Write("SİSTEM", $"Ödeme başladı: {Euro.Format(amountCents)} (işlem {transactionId})");

        if (Mode != DecisionMode.Manual)
            StartAutoInsertion();

        return _completion.Task;
    }

    /// <summary>Simülatör arayüzünden kupür atılır (müşteri rolü).</summary>
    public void Insert(long denomination)
    {
        bool rejected;
        lock (_lock)
        {
            if (State != SessionState.WaitingPayment)
                return;

            // Arıza senaryosu: ilk banknot tanınmaz, geri verilir.
            rejected = Faults.RejectFirstNote && !_firstNoteRejected && !Euro.IsCoin(denomination);
            if (rejected)
            {
                _firstNoteRejected = true;
                SetState(SessionState.NoteRejected, "Banknot okunamadı",
                    "Lütfen tekrar deneyiniz", "error", busy: false);
            }
            else
            {
                _insertedPieces.Add(denomination);
                Inserted += denomination;
                var remaining = Requested - Inserted;
                SetState(SessionState.WaitingPayment,
                    remaining > 0 ? "Para bekleniyor" : "Para alındı",
                    remaining > 0
                        ? $"Atılan {Euro.Format(Inserted)} · Kalan {Euro.Format(remaining)}"
                        : $"Atılan {Euro.Format(Inserted)}",
                    "normal", busy: false);
            }
        }

        if (rejected)
        {
            Write("SİSTEM", $"Banknot reddedildi: {Euro.Format(denomination)} (arıza senaryosu)");
            _ = ResumeAfterRejectionAsync();
            return;
        }

        Write("SİSTEM", $"Para atıldı: {Euro.Format(denomination)} · toplam {Euro.Format(Inserted)}");

        if (Inserted >= Requested)
            _ = FinishAsync();
    }

    /// <summary>Reddedilen banknot sonrası ekranı tekrar bekleme durumuna alır.</summary>
    private async Task ResumeAfterRejectionAsync()
    {
        await DelayAsync(1.5);
        lock (_lock)
        {
            if (State != SessionState.NoteRejected)
                return;
            SetState(SessionState.WaitingPayment, "Lütfen parayı atınız",
                $"Atılan {Euro.Format(Inserted)} · Kalan {Euro.Format(Requested - Inserted)}",
                "normal", busy: false);
        }
    }

    /// <summary>Sayım → para üstü hesabı → dağıtım → tamamlanma.</summary>
    private async Task FinishAsync()
    {
        lock (_lock)
        {
            if (State != SessionState.WaitingPayment)
                return;
            SetState(SessionState.Counting, "Para sayılıyor", "", "normal", busy: true);
        }
        Write("SİSTEM", $"Sayım: {Euro.Format(Inserted)}");
        await DelayAsync(1.6);

        // Arıza senaryosu: sayım sırasında sıkışma.
        if (Faults.DeviceError)
        {
            lock (_lock)
            {
                SetState(SessionState.Error, "CİHAZ ARIZASI", "Kağıt para sıkışması", "error", busy: false);
            }
            Write("SİSTEM", "Cihaz arızası: banknot sıkışması (arıza senaryosu)");
            Complete(TransactionOutcome.Error);
            return;
        }

        ChangePlan plan;
        lock (_lock)
        {
            plan = Inventory.PlanChange(Inserted - Requested);
            Change = plan;
            SetState(SessionState.Dispensing,
                plan.Dispensed > 0 ? "Para üstü veriliyor" : "İşlem tamamlanıyor",
                plan.Dispensed > 0 ? Euro.Format(plan.Dispensed) : "", "normal", busy: true);
        }

        if (plan.Dispensed > 0)
            Write("SİSTEM", "Para üstü: " + string.Join(" + ",
                plan.Items.Select(i => $"{i.Count}×{Euro.Format(i.Value)}")));
        if (plan.IsShort)
            Write("SİSTEM", $"UYARI: {Euro.Format(plan.NotDispensed)} verilemedi — kupür yetersiz");

        await DelayAsync(1.4);

        lock (_lock)
        {
            // Atılan para kasaya girer, verilen para üstü kasadan düşer.
            foreach (var piece in _insertedPieces)
                Inventory.Add(piece, 1);
            Inventory.Apply(plan);

            SetState(SessionState.Completed,
                plan.IsShort ? "ÖDEME ALINDI (eksik para üstü)" : "ÖDEME ALINDI",
                plan.IsShort
                    ? $"Verilemeyen {Euro.Format(plan.NotDispensed)} elden verilmeli"
                    : $"Para üstü {Euro.Format(plan.Dispensed)}",
                plan.IsShort ? "error" : "success", busy: false);
        }
        Write("SİSTEM", "Ödeme tamamlandı");
        Complete(TransactionOutcome.Completed);
    }

    /// <summary>POS veya simülatör iptal ettiğinde: atılan para iade edilir.</summary>
    public void RequestCancel()
    {
        lock (_lock)
        {
            if (State is SessionState.Idle or SessionState.Completed
                or SessionState.Cancelled or SessionState.Error)
                return;
        }
        _ = CancelAsync();
    }

    private async Task CancelAsync()
    {
        _autoInsert?.Cancel();

        long refund;
        lock (_lock)
        {
            refund = Inserted;
            SetState(SessionState.Refunding,
                refund > 0 ? "İşlem iptal — para iade ediliyor" : "İşlem iptal edildi",
                refund > 0 ? Euro.Format(refund) : "", "error", busy: refund > 0);
        }
        Write("SİSTEM", refund > 0
            ? $"İptal: {Euro.Format(refund)} iade ediliyor"
            : "İptal edildi");

        if (refund > 0)
            await DelayAsync(1.4);

        lock (_lock)
        {
            // İade, müşterinin attığı kupürlerin aynısıdır — para kasaya girmediği
            // için envanter değişmez.
            Change = new ChangePlan(
                _insertedPieces.GroupBy(p => p)
                    .OrderByDescending(g => g.Key)
                    .Select(g => new ChangeItem(g.Key, g.Count()))
                    .ToList(),
                refund, 0);
            SetState(SessionState.Cancelled, "İŞLEM İPTAL EDİLDİ",
                refund > 0 ? $"{Euro.Format(refund)} iade edildi" : "", "error", busy: false);
        }
        Complete(TransactionOutcome.Cancelled);
    }

    /// <summary>Simülatör arayüzündeki "sıkıştır" tuşu — anlık arıza.</summary>
    public void TriggerJam()
    {
        lock (_lock)
        {
            if (State is SessionState.Idle or SessionState.Completed)
                return;
            SetState(SessionState.Error, "CİHAZ ARIZASI", "Operatör müdahalesi gerekli", "error", busy: false);
        }
        _autoInsert?.Cancel();
        Write("SİSTEM", "Cihaz arızası tetiklendi");
        Complete(TransactionOutcome.Error);
    }

    /// <summary>Cihazı boşta duruma döndürür (yeni işleme hazır).</summary>
    public void Reset()
    {
        lock (_lock)
        {
            Requested = 0;
            Inserted = 0;
            Change = ChangePlan.Empty;
            TransactionId = null;
            _insertedPieces.Clear();
            SetState(SessionState.Idle, "Hazır", "", "normal", busy: false);
        }
    }

    /// <summary>Kasayı yeniden doldurur.</summary>
    public void RefillInventory()
    {
        lock (_lock)
        {
            Inventory = CashInventory.CreateDefault();
        }
        Write("SİSTEM", "Kasa yeniden dolduruldu");
        Changed?.Invoke();
    }

    // ------------------------------------------------------------- yardımcılar

    private void Complete(TransactionOutcome outcome)
    {
        var completion = _completion;
        _completion = null;
        completion?.TrySetResult(outcome);
    }

    /// <summary>Otomatik/rastgele modda müşteri rolünü üstlenir.</summary>
    private void StartAutoInsertion()
    {
        _autoInsert?.Cancel();
        _autoInsert = new CancellationTokenSource();
        var token = _autoInsert.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await DelayAsync(1.2, token);
                while (!token.IsCancellationRequested)
                {
                    long remaining;
                    lock (_lock)
                    {
                        if (State != SessionState.WaitingPayment)
                            return;
                        remaining = Requested - Inserted;
                    }
                    if (remaining <= 0)
                        return;

                    // Müşteri elindeki en uygun kupürü uzatır: kalan tutarı
                    // karşılayan en küçük banknot, rastgele modda bazen daha büyüğü.
                    var candidates = Euro.All.Where(v => v >= remaining).ToArray();
                    var piece = candidates.Length > 0
                        ? (Mode == DecisionMode.Random && candidates.Length > 1
                            ? candidates[_random.Next(Math.Min(2, candidates.Length))]
                            : candidates[^1])
                        : Euro.All[0];

                    Insert(piece);
                    await DelayAsync(Mode == DecisionMode.Random ? _random.Next(8, 20) / 10.0 : 1.0, token);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }, token);
    }

    private Task DelayAsync(double ratio, CancellationToken token = default) =>
        Task.Delay(Math.Max(30, (int)(StepMs * ratio)), token);

    private void SetState(SessionState state, string line1, string line2, string tone, bool busy)
    {
        State = state;
        Line1 = line1;
        Line2 = line2;
        Tone = tone;
        Busy = busy;
        Changed?.Invoke();
    }
}
