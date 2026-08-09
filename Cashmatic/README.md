# Cashmatic Entegrasyonu (.NET 8)

**Cashmatic** otomatik nakit yönetim cihazları (cash recycler) için POS
entegrasyonu. Müşteri parayı makineye atar, makine sayar ve para üstünü kendisi
verir; bu proje o akışı POS tarafından yöneten istemciyi içerir.

Protokol iki bağımsız açık kaynaktan doğrulanarak çıkarılmıştır:
Odoo Community **`pos_cashmatic`** modülü (LGPL, `odoo/odoo` reposu) ve
**`marelsrl/cashmatic-api`** JavaScript istemcisi — ayrıntılar:
[docs/PROTOCOL.md](docs/PROTOCOL.md). Üç cihaz ailesi (CashDro, Glory,
Cashmatic) içindeki en modern API budur: düz REST/JSON + Bearer token.

## Proje yapısı

| Proje | Açıklama |
|---|---|
| `src/Cashmatic.Client` | .NET 8 class library — `CashmaticClient`: login/token yenileme, StartPayment → ActiveTransaction polling → LastTransaction akışı, para çekme, cihaz bilgisi/kupür seviyeleri |
| `src/Cashmatic.Demo` | Konsol demo — cihaz bilgisi + kupür seviyeleri + tam satış akışı |
| `src/Cashmatic.MockServer` | Cashmatic REST API'sini taklit eden mock (token yönetimi + işlem simülasyonu) |
| `tests/Cashmatic.Client.Tests` | xUnit birim testleri (zarf parsing, tam akış, token düşmesi/yeniden login, hata yolları) |

## Hızlı başlangıç

```bash
dotnet build
dotnet test

# Terminal 1 — mock cihaz (http://localhost:5300, kullanıcı: demo/demo)
dotnet run --project src/Cashmatic.MockServer

# Terminal 2 — 12.50 tutarında satış
dotnet run --project src/Cashmatic.Demo -- http://localhost:5300 12.50
```

Gerçek cihazla (varsayılan: HTTPS port 50301, self-signed sertifika kabul edilir):

```bash
CASHMATIC_USER=... CASHMATIC_PASSWORD=... \
dotnet run --project src/Cashmatic.Demo -- 192.168.1.70 12.50
```

## Kütüphane kullanımı

```csharp
using Cashmatic.Client;

using var client = new CashmaticClient(new CashmaticClientOptions
{
    Host = "192.168.1.70",       // https://IP:50301
    Username = "apiuser",
    Password = "apipass",
});

client.OnTransactionProgress += s =>
    Console.WriteLine($"atılan: {s.Inserted / 100m}, verilen: {s.Dispensed / 100m}");

var result = await client.PayAsync(12.50m, reference: "FIS-000123", ct);

if (result.Completed)
{
    Console.WriteLine($"Atılan: {result.Inserted}, Para üstü: {result.Dispensed}");
    if (result.NotDispensed > 0)
        Console.WriteLine($"Cihaz {result.NotDispensed} veremedi — elden verin!");
}
```

`PayAsync` iptal edilirse (CancellationToken) cihaza `CancelPayment` gönderilir
ve müşterinin attığı paranın iadesi beklenir. Negatif tutarlar (iade) için
`WithdrawAsync` kullanılır — Odoo da negatif satırlarda StartWithdrawal çağırır.

## Güvenlik ve davranış notları

- Cihaz yalnızca yerel ağda kalmalıdır; HTTPS self-signed sertifika kullanır
  (`AllowSelfSignedCertificates` varsayılan açık — internete açmayın).
- Tutarlar daima tam sayı kuruş/cent gönderilir (`12.50 → 1250`).
- Token yönetimi otomatiktir: her işlem öncesi `RenewToken` denenir, düşerse
  `Login`'e geçilir; polling sırasında 401/403 gelirse token tazelenip devam
  edilir (Odoo davranışının aynısı).
- `notDispensed > 0` ise cihaz para üstünün bir kısmını verememiştir (kupür
  bitti vb.) — POS bu farkı kasiyerin elden vermesi için göstermelidir.
