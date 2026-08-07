using System.Collections.Concurrent;
using System.Text.Json;
using System.Xml.Linq;

namespace Glory.Client;

/// <summary>
/// Glory CASHINFINITY (CI-5 / CI-10 / CI-10X) cihazlarıyla konuşan üst seviye istemci.
///
/// Protokol (Odoo pos_glory_cash modülünden çıkarıldı):
///  - Taşıma: WebSocket, socket.io EIO=3 — ws://IP:3000 veya wss://IP:3001,
///    yol: /socket.io/?transport=websocket&amp;EIO=3
///  - Oturum katmanı JSON eventleri: login request, check credential,
///    getFunctionSetting, openSession
///  - Cihaz komutları XML ("xml send" eventiyle gönderilir, yanıt binary frame):
///    StatusRequest, InventoryRequest, ChangeRequest (ödeme), ChangeCancelRequest,
///    OccupyRequest/ReleaseRequest, ResetRequest, AdjustTimeRequest, CollectRequest
///  - Cihaz durum değişimlerini StatusChangeEvent ile kendisi push eder (polling yok).
/// </summary>
public sealed class GloryClient : IAsyncDisposable
{
    private readonly GloryClientOptions _options;
    private readonly SocketIoClient _socket;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<object>> _waiters = new();

    private long _sequenceNumber;
    private string? _sessionId;
    private Dictionary<string, int> _settings = new();
    private bool _occupied;
    private string _status = "DISCONNECTED";

    /// <summary>Cihaz durumu değiştiğinde (IDLE, WAITING_PAYMENT, COUNTING...).</summary>
    public event Action<string>? OnStatusChanged;

    /// <summary>Sayım sırasında müşterinin o ana kadar attığı tutar (kuruş).</summary>
    public event Action<long>? OnAmountInserted;

    /// <summary>Cihaz donanım hatası bildirdiğinde (SpecialDeviceError).</summary>
    public event Action<string>? OnDeviceError;

    public string Status
    {
        get => _status;
        private set
        {
            if (_status == value)
                return;
            _status = value;
            OnStatusChanged?.Invoke(value);
        }
    }

    /// <summary>Kasadaki dağıtılabilir kupür envanteri (InventoryResponse, Cash type=4).</summary>
    public IReadOnlyList<GloryDenomination> Inventory { get; private set; } = [];

    public GloryClient(GloryClientOptions options)
    {
        _options = options;
        _socket = new SocketIoClient();
        _socket.OnEvent += HandleJsonEvent;
        _socket.OnBinaryMessage += HandleBinaryMessage;
        _socket.OnClosed += () => Status = "DISCONNECTED";
    }

    /// <summary>Para birimi tutarını cihazın beklediği tam sayı kuruş değerine çevirir.</summary>
    public static long ToDeviceAmount(decimal amount) =>
        (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Bağlanır ve el sıkışmayı tamamlar: (login) → check credential →
    /// getFunctionSetting → (openSession) → AdjustTime → Status → Inventory.
    /// </summary>
    public async Task ConnectAsync(CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_options.ConnectTimeout);
        var token = timeout.Token;

        var port = _options.Port ?? (_options.UseTls ? 3001 : 3000);
        var scheme = _options.UseTls ? "wss" : "ws";
        var uri = new Uri($"{scheme}://{_options.Host}:{port}/socket.io/?transport=websocket&EIO=3");

        var connected = WaitFor("connect", token);
        _socket.OnConnected += () => Resolve("connect", true);
        await _socket.ConnectAsync(uri, _options.AllowSelfSignedCertificates, token);
        await connected;

        // Erişim kontrolü açık cihazlarda kullanıcı doğrulama
        string? gloryUserSessionId = null;
        if (_options.Username is not null)
        {
            var loginTask = WaitFor("login response", token);
            await _socket.SendEventAsync(["login request", _options.Username, _options.Password], token);
            var login = (JsonElement)await loginTask;
            if (login.TryGetProperty("ret", out var ret) && ret.GetInt32() == 0 &&
                login.TryGetProperty("session_id", out var sid))
                gloryUserSessionId = sid.GetString();
        }

        // Kimlik geçersizse cihaz "credential ng" yollar
        _ = WaitFor("credential ng", CancellationToken.None)
            .ContinueWith(_ => Status = "BAD_CREDENTIALS",
                TaskContinuationOptions.OnlyOnRanToCompletion);
        var credentialOk = WaitFor("credential ok", token);
        await _socket.SendEventAsync(["check credential", gloryUserSessionId], token);
        await credentialOk;

        // Cihaz yetenek bayrakları (OccupyEnable, SessionEnable, ...)
        var settingsTask = WaitFor("sendFunctionSetting", token);
        await _socket.SendEventAsync(["getFunctionSetting"], token);
        var settingsJson = (JsonElement)await settingsTask;
        if (settingsJson.TryGetProperty("FunctionSetting", out var fs))
            _settings = fs.EnumerateObject().ToDictionary(
                p => p.Name,
                p => int.TryParse(p.Value.ToString(), out var v) ? v : 0);

        if (GetSetting("SessionEnable"))
            await RefreshSessionAsync(token);

        await SetDateAndTimeAsync(token);

        var (_, statusResponse) = await SendXmlRequestAsync("StatusRequest", "StatusResponse",
            [new XElement("RequireVerification", new XAttribute("type", "1"))], token);
        HandleStatusElement(statusResponse);

        var (_, inventoryResponse) = await SendXmlRequestAsync("InventoryRequest", "InventoryResponse",
            [new XElement("Option", new XAttribute("type", "2"))], token);
        HandleInventoryElement(inventoryResponse);
    }

    /// <summary>
    /// Tam ödeme akışı: (occupy) → ChangeRequest → ChangeResponse bekle → (release).
    /// Cihaz bekleme/sayım/para üstü adımlarını StatusChangeEvent ile bildirir.
    /// </summary>
    public async Task<GloryPaymentResult> PayAsync(decimal amount, CancellationToken ct = default)
    {
        if (Status is "DISCONNECTED" or "BAD_CREDENTIALS" or "ERROR"
            or "WAITING_ERROR_RECOVERY" or "WAITING_REPLENISHMENT" or "COLLECTING")
            return new GloryPaymentResult { Status = Status, RequestedAmount = amount };

        if (GetSetting("OccupyEnable"))
            await OccupyAsync(ct);

        try
        {
            Interlocked.Increment(ref _sequenceNumber);
            var (_, response) = await SendXmlRequestAsync("ChangeRequest", "ChangeResponse",
                [
                    new XElement("Amount", ToDeviceAmount(amount)),
                    // Option type 1: para üstü yetersizse iptale izin ver
                    new XElement("Option", new XAttribute("type", "1")),
                ], ct);

            var status = GloryXml.ParseResult(response);
            var result = new GloryPaymentResult { Status = status, RequestedAmount = amount };

            if (status is "SUCCESS" or "CHANGE_SHORTAGE")
            {
                var cashElements = response.Descendants("Cash").ToList();
                var given = cashElements.FirstOrDefault(c => c.Attribute("type")?.Value == "1");
                var returned = cashElements.FirstOrDefault(c => c.Attribute("type")?.Value == "2");
                result = result with
                {
                    CashGiven = (given is null ? 0 : GloryXml.TotalOfCashElement(given)) / 100m,
                    CashReturned = (returned is null ? 0 : GloryXml.TotalOfCashElement(returned)) / 100m,
                    TransactionId = response.Descendants("TransactionId").FirstOrDefault()?.Value,
                };
            }
            return result;
        }
        finally
        {
            if (_occupied)
                await ReleaseAsync(CancellationToken.None);
        }
    }

    /// <summary>Devam eden ödemeyi iptal eder; müşterinin attığı para iade edilir.</summary>
    public async Task<string> CancelPaymentAsync(CancellationToken ct = default)
    {
        if (Status == "DISCONNECTED")
            return Status;

        var needsOccupy = GetSetting("OccupyEnable") && !_occupied;
        if (needsOccupy)
        {
            var occupyResult = await OccupyAsync(ct);
            if (occupyResult != "SUCCESS")
                return occupyResult;
        }

        var (statusCode, _) = await SendXmlRequestAsync("ChangeCancelRequest", "ChangeCancelResponse", [], ct);

        if (needsOccupy && _occupied)
            await ReleaseAsync(ct);

        return statusCode;
    }

    /// <summary>Cihazı sıfırlar (takılı para vb. hata durumlarından çıkmak için).</summary>
    public async Task ResetAsync(CancellationToken ct = default)
    {
        if (GetSetting("OccupyEnable") && !_occupied)
            await OccupyAsync(ct);
        await SendXmlRequestAsync("ResetRequest", "ResetResponse", [], ct);
        if (_occupied)
            await ReleaseAsync(ct);
    }

    private bool GetSetting(string name) =>
        _settings.TryGetValue(name, out var value) && value != 0;

    private async Task<string> OccupyAsync(CancellationToken ct)
    {
        var (statusCode, _) = await SendXmlRequestAsync("OccupyRequest", "OccupyResponse", [], ct);
        if (statusCode is "SUCCESS" or "OCCUPIED_BY_SELF")
            _occupied = true;
        return statusCode;
    }

    private async Task ReleaseAsync(CancellationToken ct)
    {
        await SendXmlRequestAsync("ReleaseRequest", "ReleaseResponse", [], ct);
        _occupied = false;
    }

    private async Task RefreshSessionAsync(CancellationToken ct)
    {
        var sessionTask = WaitFor("sendSessionID", ct);
        await _socket.SendEventAsync(["openSession"], ct);
        var data = (JsonElement)await sessionTask;
        if (data.TryGetProperty("SessionID", out var sid))
            _sessionId = sid.GetString();
    }

    private async Task SetDateAndTimeAsync(CancellationToken ct)
    {
        var now = DateTime.Now;
        await SendXmlRequestAsync("AdjustTimeRequest", "AdjustTimeResponse",
            [
                new XElement("Date",
                    new XAttribute("year", now.Year),
                    new XAttribute("month", now.Month),
                    new XAttribute("day", now.Day)),
                new XElement("Time",
                    new XAttribute("hour", now.Hour),
                    new XAttribute("minute", now.Minute),
                    new XAttribute("second", now.Second)),
            ], ct);
    }

    private async Task<(string StatusCode, XElement Response)> SendXmlRequestAsync(
        string requestName, string responseName, XElement[] children,
        CancellationToken ct, bool secondAttempt = false)
    {
        var request = GloryXml.BuildRequest(
            requestName, _options.PosId, _sequenceNumber, _sessionId, children);
        var responseTask = WaitFor(responseName, ct);
        await _socket.SendEventAsync(["xml send", GloryXml.Serialize(request)], ct);

        var response = (XElement)await responseTask;
        var statusCode = GloryXml.ParseResult(response);

        // Oturum düşmüşse bir kez tazeleyip aynı isteği tekrarla (Odoo davranışı)
        if (!secondAttempt && statusCode is "SESSION_TIMEOUT" or "INVALID_SESSION")
        {
            await RefreshSessionAsync(ct);
            return await SendXmlRequestAsync(requestName, responseName, children, ct, true);
        }

        return (statusCode, response);
    }

    private Task<object> WaitFor(string responseName, CancellationToken ct)
    {
        var tcs = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiters[responseName] = tcs;
        if (ct.CanBeCanceled)
            ct.Register(() => tcs.TrySetCanceled(ct));
        return tcs.Task;
    }

    private void Resolve(string responseName, object payload)
    {
        if (_waiters.TryRemove(responseName, out var tcs))
            tcs.TrySetResult(payload);
    }

    private void HandleJsonEvent(string eventName, JsonElement[] args)
    {
        Resolve(eventName, args.Length > 0 ? args[0] : default(JsonElement));
    }

    private void HandleBinaryMessage(byte[] payload)
    {
        IReadOnlyList<XElement> elements;
        try
        {
            elements = GloryXml.ParseElements(payload);
        }
        catch (System.Xml.XmlException)
        {
            return; // Bozuk frame; cihaz yeniden gönderir
        }

        foreach (var element in elements)
        {
            var name = element.Name.LocalName;
            if (_waiters.ContainsKey(name))
            {
                Resolve(name, element);
                continue;
            }

            // Beklenmeyen mesajlar: cihazın kendiliğinden push ettiği eventler
            switch (name)
            {
                case "StatusChangeEvent":
                    HandleStatusElement(element);
                    break;
                case "InventoryResponse":
                    HandleInventoryElement(element);
                    break;
                case "SpecialDeviceError":
                    var message = element.Descendants("ErrorMessage").FirstOrDefault()?.Value;
                    if (message is not null)
                        OnDeviceError?.Invoke(message);
                    break;
            }
        }
    }

    private void HandleStatusElement(XElement element)
    {
        var codeElement = element.Descendants("Code").FirstOrDefault()
            ?? element.Descendants("Status").FirstOrDefault();
        if (codeElement is null || !int.TryParse(codeElement.Value, out var code))
            return;

        Status = GloryConstants.StatusName(code);

        if (Status == "COUNTING")
        {
            var amount = element.Descendants("Amount").FirstOrDefault()?.Value;
            if (long.TryParse(amount, out var inserted))
                OnAmountInserted?.Invoke(inserted);
        }
    }

    private void HandleInventoryElement(XElement element)
    {
        // type=4: müşteriye para üstü olarak verilebilir (dağıtılabilir) nakit
        var dispensable = element.Descendants("Cash")
            .FirstOrDefault(c => c.Attribute("type")?.Value == "4");
        if (dispensable is null)
            return;
        Inventory = GloryXml.ParseCashElement(dispensable)
            .OrderBy(d => d.Value)
            .ToList();
    }

    public async ValueTask DisposeAsync() => await _socket.DisposeAsync();
}
