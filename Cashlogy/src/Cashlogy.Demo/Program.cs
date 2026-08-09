using System.Globalization;
using Cashlogy.Client;

// Cashlogy satış akışı demosu.
//
// Mock ile:        önce mock'u başlat, sonra:
//                  dotnet run --project src/Cashlogy.Demo -- localhost:5400 12.50
// Gerçek PayGate:  dotnet run --project src/Cashlogy.Demo -- 192.168.1.80:8092 12.50
//
// Mock'ta tutarı .99 ile bitirirseniz (ör. 9.99) iptal senaryosu döner.

var target = args.Length > 0 ? args[0] : "localhost:5400";
var amount = args.Length > 1
    ? decimal.Parse(args[1], CultureInfo.InvariantCulture)
    : 12.50m;

var host = target.Contains(':') ? target[..target.IndexOf(':')] : target;
var port = target.Contains(':') ? int.Parse(target[(target.IndexOf(':') + 1)..]) : 8092;

await using var client = new CashlogyClient(new CashlogyClientOptions
{
    Host = host,
    Port = port,
});

Console.WriteLine($"Cashlogy demo — PayGate: {host}:{port}, tutar: {amount:0.00}");

var initAnswer = await client.ConnectAsync();
Console.WriteLine($"Bağlandı, init yanıtı: {initAnswer}");

Console.WriteLine();
Console.WriteLine("Satış başlatılıyor; müşterinin parayı atması bekleniyor...");
var result = await client.PayAsync(amount, operationNumber: "00042");

Console.WriteLine();
Console.WriteLine($"Ham yanıt: {result.RawAnswer}");
if (result.Completed)
{
    Console.WriteLine($"Satış tamamlandı (sonuç={result.ResultCode})");
    Console.WriteLine($"  İstenen tutar   : {result.RequestedAmount:0.00}");
    Console.WriteLine($"  Tahsil edilen   : {result.Amount1:0.00}");
}
else
{
    Console.WriteLine("Satış iptal edildi");
    Console.WriteLine($"  Müşterinin attığı : {result.Amount1:0.00}");
    Console.WriteLine($"  İade edilen       : {result.Amount2:0.00}");
}
