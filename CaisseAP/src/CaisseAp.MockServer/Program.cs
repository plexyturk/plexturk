using System.Net;
using System.Net.Sockets;
using System.Text;
using CaisseAp.Client;

// Gerçek terminal olmadan geliştirme için Caisse-AP terminal simülatörü.
// Davranış, akretion/caisse-ap-ip'in resmî Python simülatörüyle birebirdir:
// zorunlu etiket kontrolü, BA=1 anında yanıt, ~2 sn işlem süresi, başarıda
// kart bilgileri (CC/CI/AC/AA/AI/AB/CF/CG) üretimi.
//
// Özel senaryolar (tutarın son iki hanesine göre):
//   .99 → müşteri vazgeçti (AE=01, AF=11)
//   .98 → kart reddedildi (AE=01, AF=04)
//
// Çalıştırma: dotnet run --project src/CaisseAp.MockServer   (port 5500)

var port = int.TryParse(Environment.GetEnvironmentVariable("CAISSEAP_MOCK_PORT"), out var p) ? p : 5500;
var listener = new TcpListener(IPAddress.Loopback, port);
listener.Start();
Console.WriteLine($"Caisse-AP terminal mock dinliyor: 127.0.0.1:{port}");

while (true)
{
    var client = await listener.AcceptTcpClientAsync();
    _ = Task.Run(() => HandleClientAsync(client));
}

static async Task HandleClientAsync(TcpClient client)
{
    using (client)
    {
        var stream = client.GetStream();
        var buffer = new byte[1024];
        var received = new StringBuilder();

        Dictionary<string, string>? request = null;
        while (request is null)
        {
            int read;
            try
            {
                read = await stream.ReadAsync(buffer);
            }
            catch (IOException)
            {
                return;
            }
            if (read == 0)
                return;
            received.Append(Encoding.ASCII.GetString(buffer, 0, read));
            request = CaisseApProtocol.TryParse(received.ToString());
        }

        Console.WriteLine($"mock: istek: {received}");
        var answer = await BuildAnswerAsync(request);
        var frame = CaisseApProtocol.Serialize(answer);
        await stream.WriteAsync(Encoding.ASCII.GetBytes(frame));
        Console.WriteLine($"mock: yanıt: {frame}");
    }
}

static async Task<Dictionary<string, string>> BuildAnswerAsync(Dictionary<string, string> request)
{
    var answer = new Dictionary<string, string>(request);

    // Zorunlu etiketler eksikse protokol hatası (simülatör davranışı)
    string[] mandatory = ["CZ", "CJ", "CA", "CB", "CD", "CE"];
    if (mandatory.Any(tag => !request.ContainsKey(tag)))
    {
        answer["AE"] = "01";
        answer["AF"] = "09";
        return answer;
    }

    // BA=1: istek alındı onayı hemen döner, işlem sonucu beklenmez
    if (request.GetValueOrDefault("BA") == "1")
    {
        answer["AE"] = "11";
        return answer;
    }

    // Müşterinin kart okutması ~2 sn sürsün
    await Task.Delay(2000);

    var amount = long.Parse(request["CB"]);
    switch (amount % 100)
    {
        case 99: // vazgeçme senaryosu
            answer["AE"] = "01";
            answer["AF"] = "11";
            return answer;
        case 98: // red senaryosu
            answer["AE"] = "01";
            answer["AF"] = "04";
            return answer;
    }

    answer["AE"] = "10";
    var check = request.GetValueOrDefault("CC") == "00C";
    if (!check)
    {
        answer["CC"] = "001"; // banka kartı, temaslı
        answer["CI"] = "1";
        answer["AC"] = Random.Shared.Next(100000, 999999).ToString();
        answer["AA"] = $"{Random.Shared.Next(100000, 999999)}######{Random.Shared.Next(1000, 9999)}";
        answer["AI"] = $"A00000000{Random.Shared.Next(10000, 99999)}";
        answer["AB"] = $"{DateTime.UtcNow.Year % 100 + 1:00}{Random.Shared.Next(1, 13):00}";
        answer["CF"] = "1010000000";
        answer["CG"] = "424242";
    }
    return answer;
}
