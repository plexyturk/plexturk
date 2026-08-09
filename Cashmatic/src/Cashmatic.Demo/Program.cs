using System.Globalization;
using System.Text.Json;
using Cashmatic.Client;

// Cashmatic satış akışı demosu.
//
// Mock sunucuyla:  önce mock'u başlat, sonra:
//                  dotnet run --project src/Cashmatic.Demo -- http://localhost:5300 12.50
// Gerçek cihazla:  dotnet run --project src/Cashmatic.Demo -- 192.168.1.70 12.50
//                  (düz IP → https://IP:50301; http:// öneki → port 80)
//
// Kullanıcı adı/şifre ortam değişkenlerinden okunur (varsayılan: demo/demo):
//   CASHMATIC_USER, CASHMATIC_PASSWORD

var target = args.Length > 0 ? args[0] : "http://localhost:5300";
var amount = args.Length > 1
    ? decimal.Parse(args[1], CultureInfo.InvariantCulture)
    : 12.50m;

var useHttps = !target.StartsWith("http://");
var hostPart = target.Replace("https://", "").Replace("http://", "").TrimEnd('/');
var host = hostPart.Contains(':') ? hostPart[..hostPart.IndexOf(':')] : hostPart;
int? port = hostPart.Contains(':') ? int.Parse(hostPart[(hostPart.IndexOf(':') + 1)..]) : null;

var options = new CashmaticClientOptions
{
    Host = host,
    Port = port,
    UseHttps = useHttps,
    Username = Environment.GetEnvironmentVariable("CASHMATIC_USER") ?? "demo",
    Password = Environment.GetEnvironmentVariable("CASHMATIC_PASSWORD") ?? "demo",
};

using var client = new CashmaticClient(options);

client.OnTransactionProgress += status =>
    Console.WriteLine($"  durum: {status.Operation} atılan={status.Inserted / 100m:0.00} verilen={status.Dispensed / 100m:0.00}");

Console.WriteLine($"Cashmatic demo — cihaz: {host}:{port?.ToString() ?? (useHttps ? "50301" : "80")}, tutar: {amount:0.00}");

var info = await client.GetDeviceInfoAsync();
Console.WriteLine($"Cihaz: {JsonSerializer.Serialize(info)}");
var levels = await client.GetAllLevelsAsync();
Console.WriteLine($"Kupür seviyeleri: {JsonSerializer.Serialize(levels)}");

Console.WriteLine();
Console.WriteLine("Satış başlatılıyor; müşterinin parayı atması bekleniyor...");

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

var result = await client.PayAsync(amount, reference: $"DEMO-{DateTime.Now:yyyyMMdd-HHmmss}", cts.Token);

Console.WriteLine();
if (result.Completed)
{
    Console.WriteLine("Satış tamamlandı");
    Console.WriteLine($"  İstenen tutar : {result.RequestedAmount:0.00}");
    Console.WriteLine($"  Atılan para   : {result.Inserted:0.00}");
    Console.WriteLine($"  Para üstü     : {result.Dispensed:0.00}");
    if (result.NotDispensed > 0)
        Console.WriteLine($"  UYARI — verilemeyen para üstü: {result.NotDispensed:0.00} (elden verin)");
}
else
{
    Console.WriteLine($"Satış iptal edildi. İade edilen: {result.Dispensed:0.00}");
}
