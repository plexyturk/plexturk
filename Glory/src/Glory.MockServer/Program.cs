using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

// Gerçek cihaz olmadan geliştirme için Glory CI cihazını taklit eden mock sunucu.
// socket.io (EIO=3) el sıkışmasını ve bruebox XML komutlarını uygular.
// ChangeRequest geldiğinde müşterinin ~3 saniyede para attığını simüle eder:
// WAITING_PAYMENT → COUNTING → DISPENSING durum eventleri + ChangeResponse.
//
// Çalıştırma: dotnet run --project src/Glory.MockServer  (http://localhost:5200)

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("GLORY_MOCK_URL") ?? "http://localhost:5200");
var app = builder.Build();

app.UseWebSockets();

app.Use(async (context, next) =>
{
    if (!context.Request.Path.StartsWithSegments("/socket.io"))
    {
        await next();
        return;
    }
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    using var ws = await context.WebSockets.AcceptWebSocketAsync();
    var session = new MockGlorySession(ws, app.Logger);
    await session.RunAsync(context.RequestAborted);
});

app.Run();

sealed class MockGlorySession(WebSocket ws, ILogger logger)
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public async Task RunAsync(CancellationToken ct)
    {
        // Engine.IO open paketi + socket.io connect onayı
        await SendTextAsync("""0{"sid":"mock-sid","upgrades":[],"pingInterval":25000,"pingTimeout":60000}""", ct);
        await SendTextAsync("40", ct);

        var buffer = new byte[64 * 1024];
        var message = new MemoryStream();
        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            message.SetLength(0);
            WebSocketReceiveResult result;
            try
            {
                do
                {
                    result = await ws.ReceiveAsync(buffer, ct);
                    if (result.MessageType == WebSocketMessageType.Close)
                        return;
                    message.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);
            }
            catch (Exception ex) when (ex is OperationCanceledException or WebSocketException)
            {
                return;
            }

            var text = Encoding.UTF8.GetString(message.ToArray());
            await HandleMessageAsync(text, ct);
        }
    }

    private async Task HandleMessageAsync(string data, CancellationToken ct)
    {
        if (data.Length == 0)
            return;

        if (data[0] == '2' && data.Length == 1) // Engine.IO ping
        {
            await SendTextAsync("3", ct);
            return;
        }

        if (!data.StartsWith("42")) // sadece socket.io eventleriyle ilgileniyoruz
            return;

        var body = JsonSerializer.Deserialize<JsonElement>(data[2..]);
        var items = body.EnumerateArray().ToArray();
        var eventName = items[0].GetString()!;
        logger.LogInformation("mock: event '{Event}'", eventName);

        switch (eventName)
        {
            case "login request":
                await SendEventAsync(ct, "login response",
                    new { ret = 0, session_id = "glory-user-session", username = items[1].ToString() });
                break;
            case "check credential":
                await SendEventAsync(ct, "credential ok", new { });
                break;
            case "getFunctionSetting":
                await SendEventAsync(ct, "sendFunctionSetting",
                    new { FunctionSetting = new { OccupyEnable = "1", SessionEnable = "1" } });
                break;
            case "openSession":
                await SendEventAsync(ct, "sendSessionID", new { SessionID = "SES-0001" });
                break;
            case "xml send":
                await HandleXmlRequestAsync(items[1].GetString()!, ct);
                break;
        }
    }

    private async Task HandleXmlRequestAsync(string xml, CancellationToken ct)
    {
        var root = XElement.Parse(xml.Replace("\0", ""));
        var name = root.Name.LocalName;
        var seqNo = root.Element("SeqNo")?.Value ?? "00000000000";
        logger.LogInformation("mock: XML {Request} (SeqNo={SeqNo})", name, seqNo);

        switch (name)
        {
            case "OccupyRequest":
            case "ReleaseRequest":
            case "AdjustTimeRequest":
            case "ResetRequest":
            case "ChangeCancelRequest":
                await SendXmlAsync(SimpleResponse(name.Replace("Request", "Response"), seqNo), ct);
                break;
            case "StatusRequest":
            {
                var response = SimpleResponse("StatusResponse", seqNo);
                response.Add(new XElement("Status", new XElement("Code", 1))); // IDLE
                await SendXmlAsync(response, ct);
                break;
            }
            case "InventoryRequest":
            {
                var response = SimpleResponse("InventoryResponse", seqNo);
                var cash = new XElement("Cash", new XAttribute("type", "4"));
                foreach (var (fv, pieces) in new (long, int)[] { (5000, 10), (2000, 20), (1000, 30), (500, 40), (100, 50) })
                    cash.Add(Denomination(fv, pieces));
                response.Add(cash);
                await SendXmlAsync(response, ct);
                break;
            }
            case "ChangeRequest":
            {
                var amount = long.Parse(root.Element("Amount")!.Value);
                _ = Task.Run(() => SimulateSaleAsync(amount, seqNo, ct), ct);
                break;
            }
        }
    }

    /// <summary>Müşterinin para atışını simüle eder ve ChangeResponse gönderir.</summary>
    private async Task SimulateSaleAsync(long amount, string seqNo, CancellationToken ct)
    {
        await SendStatusEventAsync(3, null, ct); // WAITING_PAYMENT
        await Task.Delay(1500, ct);

        // Müşteri tutarı bir üst 500'lük dilime yuvarlayarak para atmış olsun
        var totalIn = (amount + 499) / 500 * 500;
        await SendStatusEventAsync(4, totalIn, ct); // COUNTING
        await Task.Delay(1000, ct);
        await SendStatusEventAsync(5, null, ct); // DISPENSING
        await Task.Delay(500, ct);

        var response = SimpleResponse("ChangeResponse", seqNo);
        response.Add(new XElement("TransactionId", Random.Shared.Next(100000, 999999)));
        response.Add(CashElement("1", totalIn));          // müşterinin attığı
        response.Add(CashElement("2", totalIn - amount)); // para üstü
        await SendXmlAsync(response, ct);

        await SendStatusEventAsync(1, null, ct); // IDLE
    }

    private static XElement SimpleResponse(string name, string seqNo) =>
        new(name, new XAttribute("result", "0"),
            new XElement("Id", "mock-glory"), new XElement("SeqNo", seqNo));

    private static XElement Denomination(long fv, int pieces) =>
        new("Denomination", new XAttribute("fv", fv),
            new XElement("Piece", pieces), new XElement("Status", 2));

    /// <summary>Tutarı gerçekçi kupürlere bölerek Cash elementi üretir.</summary>
    private static XElement CashElement(string type, long total)
    {
        var cash = new XElement("Cash", new XAttribute("type", type));
        long remaining = total;
        foreach (var fv in new long[] { 5000, 2000, 1000, 500, 200, 100, 50, 25, 10, 5, 1 })
        {
            var pieces = (int)(remaining / fv);
            if (pieces == 0)
                continue;
            remaining -= pieces * fv;
            cash.Add(Denomination(fv, pieces));
        }
        return cash;
    }

    private async Task SendStatusEventAsync(int statusCode, long? amount, CancellationToken ct)
    {
        var statusEvent = new XElement("StatusChangeEvent", new XElement("Status", statusCode));
        if (amount is not null)
            statusEvent.Add(new XElement("Amount", amount));
        await SendXmlAsync(statusEvent, ct);
    }

    private async Task SendXmlAsync(XElement element, CancellationToken ct)
    {
        // Gerçek cihaz gibi: XML yanıtları \0 sonlandırmalı binary frame olarak gider
        var bytes = Encoding.UTF8.GetBytes(element.ToString(SaveOptions.DisableFormatting) + "\0");
        await SendAsync(bytes, WebSocketMessageType.Binary, ct);
    }

    private async Task SendEventAsync(CancellationToken ct, params object[] args)
    {
        var payload = "42" + JsonSerializer.Serialize(args);
        await SendTextAsync(payload, ct);
    }

    private Task SendTextAsync(string text, CancellationToken ct) =>
        SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, ct);

    private async Task SendAsync(byte[] bytes, WebSocketMessageType type, CancellationToken ct)
    {
        if (ws.State != WebSocketState.Open)
            return;
        await _sendLock.WaitAsync(ct);
        try
        {
            await ws.SendAsync(bytes, type, true, ct);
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
