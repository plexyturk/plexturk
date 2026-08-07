using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Glory.Client;

/// <summary>
/// Glory cihazlarının konuştuğu socket.io (Engine.IO v3, EIO=3) katmanının
/// minimal istemcisi. Harici pakete gerek kalmadan ClientWebSocket üzerine kurulur.
///
/// Çerçeveleme:
///  - Metin frame'leri: ilk karakter Engine.IO paket tipi
///    (0=open, 2=ping, 3=pong, 4=message); message ise ikinci karakter socket.io
///    tipi (0=connect, 2=event). Event gövdesi JSON dizisidir: ["eventAdı", ...arg].
///  - Binary frame'ler: Glory cihazı XML yanıtlarını ham binary olarak gönderir.
/// </summary>
public sealed class SocketIoClient : IAsyncDisposable
{
    private ClientWebSocket? _ws;
    private CancellationTokenSource? _cts;
    private Task? _receiveLoop;
    private Task? _pingLoop;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    /// <summary>Socket.io namespace bağlantısı kurulduğunda ("40" paketi) tetiklenir.</summary>
    public event Action? OnConnected;

    /// <summary>JSON event geldiğinde: (eventAdı, argümanlar).</summary>
    public event Action<string, JsonElement[]>? OnEvent;

    /// <summary>Binary frame geldiğinde (Glory XML yanıtları).</summary>
    public event Action<byte[]>? OnBinaryMessage;

    /// <summary>Bağlantı koptuğunda tetiklenir.</summary>
    public event Action? OnClosed;

    public bool IsConnected => _ws?.State == WebSocketState.Open;

    public async Task ConnectAsync(Uri uri, bool allowSelfSignedCertificates, CancellationToken ct)
    {
        _ws = new ClientWebSocket();
        if (allowSelfSignedCertificates)
            _ws.Options.RemoteCertificateValidationCallback = (_, _, _, _) => true;

        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        await _ws.ConnectAsync(uri, ct);
        _receiveLoop = Task.Run(() => ReceiveLoopAsync(_cts.Token));
    }

    /// <summary>Socket.io event'i gönderir: "42[...]" metin frame'i.</summary>
    public async Task SendEventAsync(object?[] args, CancellationToken ct = default)
    {
        var payload = "42" + JsonSerializer.Serialize(args);
        await SendTextAsync(payload, ct);
    }

    private async Task SendTextAsync(string text, CancellationToken ct)
    {
        if (_ws is null || _ws.State != WebSocketState.Open)
            throw new GloryException("WebSocket bağlantısı açık değil.");
        var bytes = Encoding.UTF8.GetBytes(text);
        await _sendLock.WaitAsync(ct);
        try
        {
            await _ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        var message = new MemoryStream();
        try
        {
            while (!ct.IsCancellationRequested && _ws!.State == WebSocketState.Open)
            {
                message.SetLength(0);
                WebSocketReceiveResult result;
                do
                {
                    result = await _ws.ReceiveAsync(buffer, ct);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        OnClosed?.Invoke();
                        return;
                    }
                    message.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Binary)
                    OnBinaryMessage?.Invoke(message.ToArray());
                else
                    HandleTextMessage(Encoding.UTF8.GetString(message.ToArray()));
            }
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
            // Normal kapanış.
        }
        catch (Exception)
        {
            OnClosed?.Invoke();
        }
    }

    private void HandleTextMessage(string data)
    {
        if (data.Length == 0)
            return;

        switch (data[0])
        {
            case '0': // Engine.IO open: ping aralığını al, ping döngüsünü başlat
                var info = JsonSerializer.Deserialize<JsonElement>(data[1..]);
                var pingInterval = info.TryGetProperty("pingInterval", out var pi)
                    ? pi.GetInt32()
                    : 25000;
                _pingLoop ??= Task.Run(() => PingLoopAsync(pingInterval, _cts!.Token));
                break;
            case '3': // pong — sağlıklı bağlantı
                break;
            case '4': // socket.io mesajı
                HandleSocketIoMessage(data[1..]);
                break;
        }
    }

    private void HandleSocketIoMessage(string data)
    {
        if (data.Length == 0)
            return;

        switch (data[0])
        {
            case '0': // connect
                OnConnected?.Invoke();
                break;
            case '2': // event
                var body = JsonSerializer.Deserialize<JsonElement>(data[1..]);
                if (body.ValueKind != JsonValueKind.Array || body.GetArrayLength() == 0)
                    return;
                var items = body.EnumerateArray().ToArray();
                var eventName = items[0].ValueKind == JsonValueKind.String
                    ? items[0].GetString()!
                    : items[0].ToString();
                OnEvent?.Invoke(eventName, items.Skip(1).ToArray());
                break;
        }
    }

    private async Task PingLoopAsync(int pingIntervalMs, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(pingIntervalMs));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
                await SendTextAsync("2", ct);
        }
        catch (OperationCanceledException)
        {
        }
        catch (GloryException)
        {
            // Bağlantı kapanmış; receive loop kapanışı raporlar.
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        if (_ws is { State: WebSocketState.Open })
        {
            try
            {
                await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
            }
            catch (WebSocketException)
            {
            }
        }
        _ws?.Dispose();
        _cts?.Dispose();
    }
}
