using System.Globalization;
using CaisseAp.Client;

// Caisse-AP kart ödeme demosu.
//
// Mock ile:         önce mock'u başlat, sonra:
//                   dotnet run --project src/CaisseAp.Demo -- localhost:5500 112.45
// Gerçek terminal:  dotnet run --project src/CaisseAp.Demo -- 192.168.1.90:8888 112.45
//
// Mock senaryoları: tutar .99 ile biterse müşteri vazgeçer, .98 ile biterse kart reddedilir.
// Negatif tutar iade işlemi başlatır (CD=1).

var target = args.Length > 0 ? args[0] : "localhost:5500";
var amount = args.Length > 1
    ? decimal.Parse(args[1], CultureInfo.InvariantCulture)
    : 112.45m;

var host = target.Contains(':') ? target[..target.IndexOf(':')] : target;
var port = target.Contains(':') ? int.Parse(target[(target.IndexOf(':') + 1)..]) : 8888;

var client = new CaisseApClient(new CaisseApClientOptions
{
    Host = host,
    Port = port,
    CaisseNumber = "01",
    CurrencyNumeric = "978", // EUR; TRY için 949
});

Console.WriteLine($"Caisse-AP demo — terminal: {host}:{port}, tutar: {amount:0.00}");
Console.WriteLine(amount >= 0
    ? "Ödeme başlatılıyor; müşterinin kartı okutması bekleniyor..."
    : "İade başlatılıyor...");

var result = await client.PayAsync(amount);

Console.WriteLine();
if (result.Approved)
{
    Console.WriteLine("Ödeme ONAYLANDI");
    Console.WriteLine($"  Tutar             : {result.RequestedAmount:0.00}");
    Console.WriteLine($"  Ödeme modu        : {result.PaymentModeName} ({result.PaymentModeCode})");
    Console.WriteLine($"  Okuma yöntemi     : {(result.ReadingMethod == "2" ? "temassız" : "temaslı")}");
    Console.WriteLine($"  Otorizasyon no    : {result.AuthorizationNumber}");
    Console.WriteLine($"  Kart (maskeli)    : {result.MaskedCardNumber}");
    Console.WriteLine($"  Kart AID          : {result.CardAid}");
    Console.WriteLine($"  Son kullanma      : {result.CardExpiry} (YYMM)");
    Console.WriteLine($"  İşyeri sözleşmesi : {result.SellerContract}");
}
else if (result.Acknowledged)
{
    Console.WriteLine("İstek terminal tarafından alındı (anında yanıt modu).");
}
else
{
    Console.WriteLine($"Ödeme BAŞARISIZ: {result.FailureReason} (AE={result.StatusCode}, AF={result.FailureCode})");
}
