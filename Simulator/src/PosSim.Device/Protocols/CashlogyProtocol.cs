using System.Net;
using System.Net.Sockets;
using System.Text;
using PosSim.Core;

namespace PosSim.Device.Protocols;

/// <summary>
/// Cashlogy PayGate protokolünün cihaz tarafı: ham TCP, '#' ayraçlı ASCII
/// telgraflar. Ayrı bir portta dinler (HTTP değil).
///
/// Diğer üçünden farkı: ara durum bildirimi yoktur. POS, ödeme telgrafını
/// gönderdikten sonra tek bir yanıt gelene kadar kör bekler — bu yüzden POS
/// ekranında para atılışı canlı izlenemez.
/// </summary>
public sealed class CashlogyProtocol(SimulatorHub hub, int port) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();

        while (!stoppingToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            _ = Task.Run(() => ServeAsync(client, stoppingToken), stoppingToken);
        }

        listener.Stop();
    }

    private async Task ServeAsync(TcpClient client, CancellationToken ct)
    {
        var session = hub.Session(DeviceKind.Cashlogy);
        session.PosConnected = true;
        session.Write("SİSTEM", "POS PayGate'e bağlandı");

        using (client)
        {
            var stream = client.GetStream();
            var buffer = new byte[1024];
            var pending = new StringBuilder();

            while (client.Connected && !ct.IsCancellationRequested)
            {
                int read;
                try
                {
                    read = await stream.ReadAsync(buffer, ct);
                }
                catch (Exception ex) when (ex is IOException or OperationCanceledException)
                {
                    break;
                }
                if (read == 0)
                    break;

                pending.Append(Encoding.ASCII.GetString(buffer, 0, read));
                var text = pending.ToString();
                if (!text.EndsWith('#'))
                    continue; // telgraf henüz tamamlanmadı
                pending.Clear();

                session.Write("POS→CİHAZ", text);
                var answer = await BuildAnswerAsync(session, text);
                session.Write("CİHAZ→POS", answer);
                await stream.WriteAsync(Encoding.ASCII.GetBytes(answer), ct);

                if (text == "#E#")
                    break;
            }
        }

        session.PosConnected = false;
        session.Write("SİSTEM", "POS bağlantısı kapandı");
    }

    private static async Task<string> BuildAnswerAsync(DeviceSession session, string command)
    {
        if (command is "#I#" or "#E#" || command.StartsWith("#G#"))
            return "#WR:OK#0#0#0#0#";

        if (!command.StartsWith("#C#"))
            return "#WR:ERROR#0#0#0#0#";

        // #C#opnum#1#tutar#... → tutar 4. alan
        var tokens = command.Trim('#').Split('#');
        var amount = long.Parse(tokens[3]);
        var operationNumber = tokens[1];

        var outcome = await session.StartPaymentAsync(amount, operationNumber);

        return outcome switch
        {
            TransactionOutcome.Completed => $"#WR:LEVEL#{amount}#{session.Change.NotDispensed}#0#0#",
            TransactionOutcome.Cancelled => $"#WR:CANCEL#{session.Change.Dispensed}#{session.Change.Dispensed}#0#0#",
            _ => "#WR:ERROR#0#0#0#0#",
        };
    }
}
