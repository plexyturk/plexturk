using System.Globalization;
using Glory.Client;

// Glory satış akışı demosu.
//
// Mock sunucuyla:  önce mock'u başlat, sonra:
//                  dotnet run --project src/Glory.Demo -- localhost:5200 12.50
// Gerçek cihazla:  dotnet run --project src/Glory.Demo -- wss://192.168.1.60 12.50
//                  (wss öneki port 3001 + TLS seçer; düz IP → ws://IP:3000)
//
// Erişim kontrolü açık cihazlar için: GLORY_USER, GLORY_PASSWORD ortam değişkenleri.

var target = args.Length > 0 ? args[0] : "localhost:5200";
var amount = args.Length > 1
    ? decimal.Parse(args[1], CultureInfo.InvariantCulture)
    : 12.50m;

var useTls = target.StartsWith("wss://");
var hostPart = target.Replace("wss://", "").Replace("ws://", "");
var host = hostPart.Contains(':') ? hostPart[..hostPart.IndexOf(':')] : hostPart;
int? port = hostPart.Contains(':') ? int.Parse(hostPart[(hostPart.IndexOf(':') + 1)..]) : null;

var options = new GloryClientOptions
{
    Host = host,
    Port = port,
    UseTls = useTls,
    Username = Environment.GetEnvironmentVariable("GLORY_USER"),
    Password = Environment.GetEnvironmentVariable("GLORY_PASSWORD"),
    PosId = "GloryDemo",
};

await using var client = new GloryClient(options);

client.OnStatusChanged += status => Console.WriteLine($"  durum: {status}");
client.OnAmountInserted += inserted => Console.WriteLine($"  atılan: {inserted / 100m:0.00}");
client.OnDeviceError += error => Console.WriteLine($"  CİHAZ HATASI: {error}");

Console.WriteLine($"Glory demo — cihaz: {host}:{port?.ToString() ?? (useTls ? "3001" : "3000")}, tutar: {amount:0.00}");
await client.ConnectAsync();
Console.WriteLine($"Bağlandı. Kasadaki dağıtılabilir kupürler:");
foreach (var denomination in client.Inventory)
    Console.WriteLine($"  {denomination.Value / 100m,8:0.00} × {denomination.Pieces,-4} ({denomination.Status})");

Console.WriteLine();
Console.WriteLine("Satış başlatılıyor; müşterinin parayı atması bekleniyor...");

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
    _ = client.CancelPaymentAsync();
};

var result = await client.PayAsync(amount, cts.Token);

Console.WriteLine();
if (result.Completed)
{
    Console.WriteLine($"Satış tamamlandı (TransactionId={result.TransactionId}, sonuç={result.Status})");
    Console.WriteLine($"  İstenen tutar : {result.RequestedAmount:0.00}");
    Console.WriteLine($"  Atılan para   : {result.CashGiven:0.00}");
    Console.WriteLine($"  Para üstü     : {result.CashReturned:0.00}");
}
else
{
    Console.WriteLine($"Satış tamamlanmadı: {result.Status}");
}
