using System.Text.Json;
using System.Threading.Channels;
using PosSim.Core;

namespace PosSim.Device;

/// <summary>
/// Dört cihazın oturumlarını tutar ve her durum değişikliğini tarayıcıya
/// (SSE ile) yayınlar. Protokol katmanı da, görsel arayüz de aynı oturumu
/// kullanır — ekranda görünen ile telden geçen böylece hep aynı kalır.
/// </summary>
public sealed class SimulatorHub
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = null };

    private readonly List<Channel<string>> _subscribers = [];
    private readonly object _subscriberLock = new();

    public SimulatorHub()
    {
        foreach (var info in DeviceCatalog.All)
        {
            var session = new DeviceSession(info.Kind);
            session.Changed += () => Publish(StateEvent(session));
            session.Logged += entry => Publish(LogEvent(session.Kind, entry));
            Sessions[info.Kind] = session;
        }
    }

    public Dictionary<DeviceKind, DeviceSession> Sessions { get; } = [];

    public DeviceSession Session(DeviceKind kind) => Sessions[kind];

    // ------------------------------------------------------------ abonelik

    public ChannelReader<string> Subscribe(out Channel<string> channel)
    {
        channel = Channel.CreateUnbounded<string>();
        lock (_subscriberLock)
            _subscribers.Add(channel);
        return channel.Reader;
    }

    public void Unsubscribe(Channel<string> channel)
    {
        lock (_subscriberLock)
            _subscribers.Remove(channel);
    }

    private void Publish(string payload)
    {
        lock (_subscriberLock)
        {
            foreach (var subscriber in _subscribers)
                subscriber.Writer.TryWrite(payload);
        }
    }

    // ------------------------------------------------------------- olaylar

    /// <summary>Bir cihazın tam durum anlık görüntüsü.</summary>
    public string StateEvent(DeviceSession session)
    {
        var info = DeviceCatalog.Get(session.Kind);
        return JsonSerializer.Serialize(new
        {
            type = "state",
            device = session.Kind.ToString(),
            name = info.Name,
            vendor = info.Vendor,
            transport = info.Transport,
            statusStyle = info.StatusStyle,
            accent = info.Accent,
            screenLabel = info.ScreenLabel,
            state = session.State.ToString(),
            line1 = session.Line1,
            line2 = session.Line2,
            tone = session.Tone,
            busy = session.Busy,
            posConnected = session.PosConnected,
            requested = session.Requested,
            inserted = session.Inserted,
            dispensed = session.Change.Dispensed,
            notDispensed = session.Change.NotDispensed,
            transactionId = session.TransactionId,
            changeItems = session.Change.Items
                .Select(i => new { value = i.Value, count = i.Count }).ToArray(),
            inventory = Euro.All
                .Select(v => new { value = v, pieces = session.Inventory.PiecesOf(v) }).ToArray(),
            mode = session.Mode.ToString(),
            stepMs = session.StepMs,
            faults = new
            {
                changeShortage = session.Faults.ChangeShortage,
                rejectFirstNote = session.Faults.RejectFirstNote,
                deviceError = session.Faults.DeviceError,
                sessionDrop = session.Faults.SessionDrop,
            },
        }, Json);
    }

    private static string LogEvent(DeviceKind kind, LogEntry entry) =>
        JsonSerializer.Serialize(new
        {
            type = "log",
            device = kind.ToString(),
            time = entry.Time,
            dir = entry.Direction,
            text = entry.Text,
        }, Json);

    /// <summary>Yeni abone bağlandığında mevcut durumun tamamını gönderir.</summary>
    public IEnumerable<string> Snapshot()
    {
        foreach (var session in Sessions.Values)
        {
            yield return StateEvent(session);
            foreach (var entry in session.Log)
                yield return LogEvent(session.Kind, entry);
        }
    }
}
