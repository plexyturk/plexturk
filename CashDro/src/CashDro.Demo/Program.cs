using System.Globalization;
using CashDro.Client;

// CashDro satış akışı demosu.
//
// Gerçek cihazla:  dotnet run --project src/CashDro.Demo -- https://192.168.1.50 12.50
// Mock sunucuyla:  önce mock'u başlat, sonra:
//                  dotnet run --project src/CashDro.Demo -- http://localhost:5100 12.50
//
// Kullanıcı adı/şifre ortam değişkenlerinden okunur (varsayılan: demo/demo):
//   CASHDRO_USER, CASHDRO_PASSWORD

var baseAddress = new Uri(args.Length > 0 ? args[0] : "http://localhost:5100");
var amount = args.Length > 1
    ? decimal.Parse(args[1], CultureInfo.InvariantCulture)
    : 12.50m;

var options = new CashdroClientOptions
{
    BaseAddress = baseAddress,
    UserName = Environment.GetEnvironmentVariable("CASHDRO_USER") ?? "demo",
    Password = Environment.GetEnvironmentVariable("CASHDRO_PASSWORD") ?? "demo",
    PosId = "1",
    PosUser = "kasiyer1",
};

using var client = new CashdroClient(options);

Console.WriteLine($"CashDro demo — cihaz: {baseAddress}, tutar: {amount:0.00}");
Console.WriteLine("Satış başlatılıyor; müşterinin parayı atması bekleniyor...");

// Ctrl+C ile iptal: cihazdaki operasyon da finishOperation ile kapatılır.
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

var progress = new Progress<CashdroOperationStatus>(s =>
    Console.WriteLine($"  durum: state={s.State} totalin={s.TotalIn} totalout={s.TotalOut}"));

var result = await client.ExecuteSaleAsync(amount, progress, cts.Token);

Console.WriteLine();
if (result.Completed)
{
    Console.WriteLine($"Satış tamamlandı (operationId={result.OperationId})");
    Console.WriteLine($"  İstenen tutar : {result.RequestedAmount:0.00}");
    Console.WriteLine($"  Atılan para   : {result.TotalInserted:0.00}");
    Console.WriteLine($"  Para üstü     : {result.ChangeGiven:0.00}");
}
else
{
    Console.WriteLine($"Satış iptal edildi (operationId={result.OperationId}).");
}
