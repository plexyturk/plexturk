# CashDro Entegrasyonu (.NET 8)

İspanyol **Azkoyen** firmasının **CashDro** markalı otomatik nakit yönetim
cihazları (cash recycler) için **Cashdro3WS** web servisi entegrasyonu.
Müşteri parayı makineye atar, makine para üstünü kendisi verir; bu proje o
akışı POS tarafından yöneten istemciyi içerir.

Protokol, herkese açık kaynaklardan (Odoo/OCA `pos_cashdro` modülü, AGPL-3)
tersine mühendislikle çıkarılmıştır — ayrıntılar: [docs/PROTOCOL.md](docs/PROTOCOL.md).
Resmî "CashDro Integration Document" NDA arkasındadır; tam type/state kodları
için Azkoyen/CashDro'dan talep edilmelidir.

## Proje yapısı

| Proje | Açıklama |
|---|---|
| `src/CashDro.Client` | .NET 8 class library — `CashdroClient`: startOperation → acknowledge → askOperation (polling) → finishOperation akışı |
| `src/CashDro.Demo` | Konsol demo — tam satış akışını çalıştırır (gerçek cihaz veya mock) |
| `src/CashDro.MockServer` | Cashdro3WS'yi taklit eden mock sunucu — cihaz olmadan geliştirme/test |
| `tests/CashDro.Client.Tests` | xUnit birim testleri (tutar dönüşümü, URL kurulumu, yanıt parsing, tam akış) |

## Hızlı başlangıç

```bash
dotnet build
dotnet test

# Terminal 1 — mock cihaz (http://localhost:5100)
dotnet run --project src/CashDro.MockServer

# Terminal 2 — 12.50 tutarında satış
dotnet run --project src/CashDro.Demo -- http://localhost:5100 12.50
```

Gerçek cihazla (cihazda Configuration → General parameters → Web Integration →
**Enable HTTP** açık olmalı):

```bash
CASHDRO_USER=... CASHDRO_PASSWORD=... \
dotnet run --project src/CashDro.Demo -- https://192.168.1.50 12.50
```

## Kütüphane kullanımı

```csharp
using CashDro.Client;

var options = new CashdroClientOptions
{
    BaseAddress = new Uri("https://192.168.1.50"),
    UserName = "wsuser",
    Password = "wspass",
    PosId = "1",
    PosUser = "kasiyer1",
};

using var client = new CashdroClient(options);

var result = await client.ExecuteSaleAsync(12.50m,
    progress: new Progress<CashdroOperationStatus>(s => Console.WriteLine(s.State)),
    ct: cancellationToken);

if (result.Completed)
    Console.WriteLine($"Atılan: {result.TotalInserted}, Para üstü: {result.ChangeGiven}");
```

`ExecuteSaleAsync` iptal edilirse (CancellationToken) cihazdaki operasyon da
`finishOperation` ile kapatılır ve müşterinin attığı para iade edilir.

## Güvenlik notları

- Kimlik doğrulama düz query string'dir (`name`/`password`) — cihaz **yalnızca
  yerel ağda** kalmalı, internete açılmamalıdır.
- Cihazlar self-signed sertifika kullanır; `AllowSelfSignedCertificates`
  varsayılan olarak açıktır, yalnızca yerel ağda kabul edilebilir.
- Tutarlar daima tam sayı kuruş/cent olarak gönderilir (`12.50 → 1250`);
  floating-point artıkları cihazın operasyonu reddetmesine yol açar.
