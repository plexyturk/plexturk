# Glory Entegrasyonu (.NET 8)

**Glory** (Glory Global Solutions) **CASHINFINITY** serisi otomatik nakit yönetim
cihazları — **CI-5, CI-10, CI-10X** (firmware ISP-K05H/B v18.40+) — için POS
entegrasyonu. Müşteri parayı makineye atar, makine sayar ve para üstünü kendisi
verir; bu proje o akışı POS tarafından yöneten istemciyi içerir.

Protokol, Odoo 19 Community'nin resmî **`pos_glory_cash`** modülünden (LGPL,
`odoo/odoo` reposu, `addons/pos_glory_cash`) tersine mühendislikle çıkarılmıştır —
ayrıntılar: [docs/PROTOCOL.md](docs/PROTOCOL.md). Resmî ve eksiksiz referans,
Glory'nin NDA'lı **"IF Specification"** dokümanıdır.

## Proje yapısı

| Proje | Açıklama |
|---|---|
| `src/Glory.Client` | .NET 8 class library — `GloryClient` (üst seviye akış), `SocketIoClient` (Engine.IO v3 çerçeveleme), `GloryXml` (bruebox XML zarfı), tam durum/sonuç kod tabloları |
| `src/Glory.Demo` | Konsol demo — bağlantı + envanter + tam satış akışı |
| `src/Glory.MockServer` | Glory cihazını taklit eden mock (socket.io el sıkışması + XML komutları + durum eventleri) |
| `tests/Glory.Client.Tests` | xUnit birim testleri (XML zarfı, kupür/sonuç/durum parsing, doğrulama mantığı) |

## Hızlı başlangıç

```bash
dotnet build
dotnet test

# Terminal 1 — mock cihaz (http://localhost:5200)
dotnet run --project src/Glory.MockServer

# Terminal 2 — 12.50 tutarında satış
dotnet run --project src/Glory.Demo -- localhost:5200 12.50
```

Gerçek cihazla:

```bash
# HTTP (ws://IP:3000)
dotnet run --project src/Glory.Demo -- 192.168.1.60 12.50

# HTTPS (wss://IP:3001, self-signed sertifika kabul edilir)
GLORY_USER=... GLORY_PASSWORD=... \
dotnet run --project src/Glory.Demo -- wss://192.168.1.60 12.50
```

## Kütüphane kullanımı

```csharp
using Glory.Client;

await using var client = new GloryClient(new GloryClientOptions
{
    Host = "192.168.1.60",
    UseTls = true,          // wss://IP:3001
    Username = "wsuser",    // erişim kontrolü kapalıysa null bırakın
    Password = "wspass",
    PosId = "FusionPos",
});

client.OnStatusChanged  += s => Console.WriteLine($"durum: {s}");
client.OnAmountInserted += a => Console.WriteLine($"atılan: {a / 100m}");

await client.ConnectAsync();          // login → settings → session → saat → durum → envanter
var result = await client.PayAsync(12.50m);

if (result.Completed)
    Console.WriteLine($"{result.CashGiven} alındı, {result.CashReturned} para üstü, işlem {result.TransactionId}");
```

CashDro'nun aksine polling yoktur: cihaz `StatusChangeEvent` push'larıyla
(WAITING_PAYMENT → COUNTING → DISPENSING) durumu kendisi bildirir; `PayAsync`
`ChangeResponse` gelene kadar bekler. İptal için `CancelPaymentAsync()`.

## Güvenlik notları

- Cihaz yalnızca yerel ağda kalmalıdır; wss self-signed sertifika kullanır
  (`AllowSelfSignedCertificates` varsayılan açık — internete açmayın).
- Tutarlar daima tam sayı kuruş/cent gönderilir (`12.50 → 1250`).
- `OccupyEnable` açık cihazlarda her operasyon `OccupyRequest`/`ReleaseRequest`
  ile sarılır; `SessionEnable` açıksa oturum düşmelerinde istek otomatik yinelenir.
