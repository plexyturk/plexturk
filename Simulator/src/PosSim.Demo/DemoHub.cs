using System.Text.Json;
using System.Threading.Channels;
using PosSim.Core;

namespace PosSim.Demo;

/// <summary>POS ekranına durum ve günlük yayınlar (SSE).</summary>
public sealed class DemoHub
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = null };

    private readonly List<Channel<string>> _subscribers = [];
    private readonly List<string> _history = [];
    private readonly object _lock = new();

    private string? _lastState;

    public ChannelReader<string> Subscribe(out Channel<string> channel)
    {
        channel = Channel.CreateUnbounded<string>();
        lock (_lock)
            _subscribers.Add(channel);
        return channel.Reader;
    }

    public void Unsubscribe(Channel<string> channel)
    {
        lock (_lock)
            _subscribers.Remove(channel);
    }

    public void PublishState(PosTransaction transaction)
    {
        var payload = JsonSerializer.Serialize(new
        {
            type = "state",
            device = transaction.Device.ToString(),
            name = DeviceCatalog.Get(transaction.Device).Name,
            transport = DeviceCatalog.Get(transaction.Device).Transport,
            statusStyle = DeviceCatalog.Get(transaction.Device).StatusStyle,
            accent = DeviceCatalog.Get(transaction.Device).Accent,
            phase = transaction.Phase,
            status = transaction.Status,
            requested = transaction.Requested,
            inserted = transaction.Inserted,
            dispensed = transaction.Dispensed,
            notDispensed = transaction.NotDispensed,
            outcome = transaction.Outcome,
            detail = transaction.Detail,
            reference = transaction.Reference,
        }, Json);

        _lastState = payload;
        Publish(payload);
    }

    public void Log(DeviceKind device, string text)
    {
        var payload = JsonSerializer.Serialize(new
        {
            type = "log",
            device = device.ToString(),
            time = DateTime.Now.ToString("HH:mm:ss.fff"),
            text,
        }, Json);

        lock (_lock)
        {
            _history.Add(payload);
            while (_history.Count > 200)
                _history.RemoveAt(0);
        }
        Publish(payload);
    }

    private void Publish(string payload)
    {
        lock (_lock)
        {
            foreach (var subscriber in _subscribers)
                subscriber.Writer.TryWrite(payload);
        }
    }

    public IEnumerable<string> Snapshot()
    {
        lock (_lock)
        {
            foreach (var entry in _history)
                yield return entry;
        }
        if (_lastState is not null)
            yield return _lastState;
    }
}
