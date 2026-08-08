using System.Net;
using System.Net.Sockets;
using System.Text;

// Gerçek PayGate olmadan geliştirme için Cashlogy PayGate'i taklit eden mock
// TCP sunucu. #C# ödeme komutunda müşterinin ~3 saniyede parayı attığını
// simüle eder ve #WR:LEVEL# yanıtı döner.
//
// Tutarı .99 ile biten ödemeler (ör. 9.99 → 999) iptal senaryosunu tetikler:
// müşteri vazgeçmiş gibi #WR:CANCEL#<atılan>#<iade>#0#0# döner.
//
// Çalıştırma: dotnet run --project src/Cashlogy.MockServer   (port 5400)

var port = int.TryParse(Environment.GetEnvironmentVariable("CASHLOGY_MOCK_PORT"), out var p) ? p : 5400;
var listener = new TcpListener(IPAddress.Loopback, port);
listener.Start();
Console.WriteLine($"Cashlogy PayGate mock dinliyor: 127.0.0.1:{port}");

while (true)
{
    var client = await listener.AcceptTcpClientAsync();
    _ = Task.Run(() => HandleClientAsync(client));
}

static async Task HandleClientAsync(TcpClient client)
{
    Console.WriteLine("mock: POS bağlandı");
    using (client)
    {
        var stream = client.GetStream();
        var buffer = new byte[1024];
        var pending = new StringBuilder();

        while (client.Connected)
        {
            int read;
            try
            {
                read = await stream.ReadAsync(buffer);
            }
            catch (IOException)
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

            Console.WriteLine($"mock: komut alındı: {text}");
            var answer = await BuildAnswerAsync(text);
            await stream.WriteAsync(Encoding.ASCII.GetBytes(answer));
            Console.WriteLine($"mock: yanıt gönderildi: {answer}");

            if (text == "#E#")
                break;
        }
    }
    Console.WriteLine("mock: POS ayrıldı");
}

static async Task<string> BuildAnswerAsync(string command)
{
    if (command == "#I#")
        return "#WR:OK#0#0#0#0#";
    if (command == "#E#")
        return "#WR:OK#0#0#0#0#";
    if (command.StartsWith("#G#"))
        return "#WR:OK#0#0#0#0#";

    if (command.StartsWith("#C#"))
    {
        // #C#opnum#1#tutar#... → tutar 4. token
        var tokens = command.Trim('#').Split('#');
        var amount = long.Parse(tokens[3]);

        // Müşterinin parayı atması ~3 sn sürsün
        await Task.Delay(3000);

        if (amount % 100 == 99)
        {
            // İptal senaryosu: müşteri 10.00 atmış, tamamı iade edilmiş
            return "#WR:CANCEL#1000#1000#0#0#";
        }

        // Başarı: referans koddaki örnek biçiminde, tahsil edilen tutarla
        return $"#WR:LEVEL#{amount}#0#0#0#";
    }

    return "#WR:ERROR#0#0#0#0#";
}
