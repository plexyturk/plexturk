using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using PosSim.Core;

namespace PosSim.Device.Protocols;

/// <summary>
/// Glory CASHINFINITY protokolünün cihaz tarafı: WebSocket üzerinden
/// socket.io (EIO=3) çerçeveleme, JSON oturum eventleri ve binary XML komutlar.
///
/// Diğer üç cihazdan farkı: durum değişikliklerini POS yoklamaz, cihaz
/// StatusChangeEvent ile kendisi iter. Bu yüzden oturum durumu değiştikçe
/// bağlı POS'a kendiliğinden XML olayı gönderilir.
/// </summary>
public static class GloryProtocol
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = null };

    public static void Map(WebApplication app, SimulatorHub hub)
    {
        app.Map("/socket.io/", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = 400;
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            var session = hub.Session(DeviceKind.Glory);
            var connection = new GloryConnection(socket, session);
            await connection.RunAsync(context.RequestAborted);
        });
    }

    private sealed class GloryConnection(WebSocket socket, DeviceSession session)
    {
        private readonly SemaphoreSlim _sendLock = new(1, 1);
        private string _sessionId = "SES-0001";
        private bool _sessionDropArmed;

        public async Task RunAsync(CancellationToken ct)
        {
            session.PosConnected = true;
            session.Write("SİSTEM", "POS WebSocket bağlandı");

            // Engine.IO açılış paketi + socket.io bağlantı onayı.
            await SendTextAsync("""0{"sid":"sim","upgrades":[],"pingInterval":25000,"pingTimeout":60000}""", ct);
            await SendTextAsync("40", ct);

            void OnChanged() => _ = PushStatusAsync(ct);
            session.Changed += OnChanged;

            try
            {
                var buffer = new byte[16 * 1024];
                var message = new MemoryStream();
                while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    message.SetLength(0);
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await socket.ReceiveAsync(buffer, ct);
                        if (result.MessageType == WebSocketMessageType.Close)
                            return;
                        message.Write(buffer, 0, result.Count);
                    } while (!result.EndOfMessage);

                    await HandleAsync(Encoding.UTF8.GetString(message.ToArray()), ct);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or WebSocketException)
            {
            }
            finally
            {
                session.Changed -= OnChanged;
                session.PosConnected = false;
                session.Write("SİSTEM", "POS WebSocket ayrıldı");
            }
        }

        private async Task HandleAsync(string data, CancellationToken ct)
        {
            if (data.Length == 0)
                return;

            if (data == "2")
            {
                await SendTextAsync("3", ct); // Engine.IO ping/pong
                return;
            }
            if (!data.StartsWith("42"))
                return;

            var items = JsonSerializer.Deserialize<JsonElement>(data[2..]).EnumerateArray().ToArray();
            var eventName = items[0].GetString()!;

            switch (eventName)
            {
                case "login request":
                    session.Write("POS→CİHAZ", "login request");
                    await SendEventAsync(ct, "login response",
                        new { ret = 0, session_id = "glory-user", username = items[1].ToString() });
                    break;

                case "check credential":
                    session.Write("POS→CİHAZ", "check credential");
                    await SendEventAsync(ct, "credential ok", new { });
                    break;

                case "getFunctionSetting":
                    session.Write("POS→CİHAZ", "getFunctionSetting");
                    await SendEventAsync(ct, "sendFunctionSetting",
                        new { FunctionSetting = new { OccupyEnable = "1", SessionEnable = "1" } });
                    break;

                case "openSession":
                    _sessionId = "SES-" + Random.Shared.Next(1000, 9999);
                    session.Write("POS→CİHAZ", "openSession");
                    await SendEventAsync(ct, "sendSessionID", new { SessionID = _sessionId });
                    break;

                case "xml send":
                    await HandleXmlAsync(items[1].GetString()!, ct);
                    break;
            }
        }

        private async Task HandleXmlAsync(string xml, CancellationToken ct)
        {
            var root = XElement.Parse(xml.Replace("\0", ""));
            var name = root.Name.LocalName;
            var seqNo = root.Element("SeqNo")?.Value ?? "00000000000";
            session.Write("POS→CİHAZ", $"XML {name}");

            switch (name)
            {
                case "OccupyRequest":
                case "ReleaseRequest":
                case "AdjustTimeRequest":
                case "ResetRequest":
                    await SendXmlAsync(Response(name.Replace("Request", "Response"), seqNo, 0), ct);
                    break;

                case "ChangeCancelRequest":
                    session.RequestCancel();
                    await SendXmlAsync(Response("ChangeCancelResponse", seqNo, 0), ct);
                    break;

                case "StatusRequest":
                {
                    var response = Response("StatusResponse", seqNo, 0);
                    response.Add(new XElement("Status", new XElement("Code", GloryStatusCode())));
                    await SendXmlAsync(response, ct);
                    break;
                }

                case "InventoryRequest":
                {
                    var response = Response("InventoryResponse", seqNo, 0);
                    response.Add(InventoryCash());
                    await SendXmlAsync(response, ct);
                    break;
                }

                case "ChangeRequest":
                {
                    // Arıza senaryosu: oturum bir kez düşer, POS openSession ile
                    // tazeleyip aynı isteği tekrarlar (istemcideki otomatik toparlanma).
                    if (session.Faults.SessionDrop && !_sessionDropArmed)
                    {
                        _sessionDropArmed = true;
                        session.Write("CİHAZ→POS", "ChangeResponse result=22 (SESSION_TIMEOUT, arıza senaryosu)");
                        await SendXmlAsync(Response("ChangeResponse", seqNo, 22), ct);
                        break;
                    }

                    var amount = long.Parse(root.Element("Amount")!.Value);
                    var transactionId = Random.Shared.Next(100000, 999999).ToString();
                    var completion = session.StartPaymentAsync(amount, transactionId);

                    // Yanıtı beklerken okuma döngüsü açık kalmalı: iptal isteği
                    // (ChangeCancelRequest) bu sırada gelebilir.
                    _ = Task.Run(async () =>
                    {
                        var outcome = await completion;
                        var result = outcome switch
                        {
                            TransactionOutcome.Completed when session.Change.IsShort => 10,
                            TransactionOutcome.Completed => 0,
                            TransactionOutcome.Cancelled => 1,
                            _ => 100,
                        };
                        var response = Response("ChangeResponse", seqNo, result);
                        response.Add(new XElement("TransactionId", transactionId));
                        response.Add(CashElement("1", session.Inserted));
                        response.Add(CashElement("2", session.Change.Dispensed));
                        session.Write("CİHAZ→POS", $"ChangeResponse result={result}");
                        await SendXmlAsync(response, ct);
                    }, ct);
                    break;
                }
            }
        }

        /// <summary>Oturum durumunu Glory durum koduna çevirip POS'a iter.</summary>
        private async Task PushStatusAsync(CancellationToken ct)
        {
            try
            {
                var statusEvent = new XElement("StatusChangeEvent",
                    new XElement("Status", GloryStatusCode()));
                if (session.State == SessionState.Counting || session.State == SessionState.WaitingPayment)
                    statusEvent.Add(new XElement("Amount", session.Inserted));
                await SendXmlAsync(statusEvent, ct);
            }
            catch (Exception ex) when (ex is OperationCanceledException or WebSocketException)
            {
            }
        }

        private int GloryStatusCode() => session.State switch
        {
            SessionState.WaitingPayment => 3,   // WAITING_PAYMENT
            SessionState.NoteRejected => 3,
            SessionState.Counting => 4,         // COUNTING
            SessionState.Dispensing => 5,       // DISPENSING
            SessionState.Refunding => 9,        // CANCELLING
            SessionState.Error => 13,           // ERROR
            _ => 1,                             // IDLE
        };

        private static XElement Response(string name, string seqNo, int result) =>
            new(name, new XAttribute("result", result.ToString()),
                new XElement("Id", "glory-sim"), new XElement("SeqNo", seqNo));

        /// <summary>Envanteri Glory'nin Cash type=4 (dağıtılabilir) yapısında verir.</summary>
        private XElement InventoryCash()
        {
            var cash = new XElement("Cash", new XAttribute("type", "4"));
            foreach (var value in Euro.All)
                cash.Add(Denomination(value, session.Inventory.PiecesOf(value)));
            return cash;
        }

        private static XElement Denomination(long value, int pieces) =>
            new("Denomination", new XAttribute("fv", value),
                new XElement("Piece", pieces), new XElement("Status", pieces > 0 ? 2 : 0));

        /// <summary>Tutarı kupürlere bölerek Cash elementi üretir.</summary>
        private static XElement CashElement(string type, long total)
        {
            var cash = new XElement("Cash", new XAttribute("type", type));
            var remaining = total;
            foreach (var value in Euro.All)
            {
                var pieces = (int)(remaining / value);
                if (pieces == 0)
                    continue;
                remaining -= pieces * value;
                cash.Add(Denomination(value, pieces));
            }
            return cash;
        }

        private async Task SendXmlAsync(XElement element, CancellationToken ct)
        {
            var bytes = Encoding.UTF8.GetBytes(element.ToString(SaveOptions.DisableFormatting) + "\0");
            await SendAsync(bytes, WebSocketMessageType.Binary, ct);
        }

        private Task SendEventAsync(CancellationToken ct, params object[] args) =>
            SendTextAsync("42" + JsonSerializer.Serialize(args, Json), ct);

        private Task SendTextAsync(string text, CancellationToken ct) =>
            SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, ct);

        private async Task SendAsync(byte[] bytes, WebSocketMessageType type, CancellationToken ct)
        {
            if (socket.State != WebSocketState.Open)
                return;
            await _sendLock.WaitAsync(ct);
            try
            {
                await socket.SendAsync(bytes, type, true, ct);
            }
            catch (Exception ex) when (ex is OperationCanceledException or WebSocketException)
            {
            }
            finally
            {
                _sendLock.Release();
            }
        }
    }
}
