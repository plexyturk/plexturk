# Caisse-AP Entegrasyonu (.NET 8)

**Caisse-AP over IP (Concert)** — Fransa pazarındaki **Ingenico ve Verifone**
kart POS terminallerinin yerel ağ üzerinden POS yazılımına bağlanma protokolü.
Serideki nakit cihazlarının (CashDro, Glory, Cashmatic, Cashlogy) aksine bu
bir **kart ödeme terminali** entegrasyonudur: tutar terminale gönderilir,
müşteri kartını okutur, terminal onay/red sonucunu döner.

Protokol, Akretion'un açık kaynak referansından çıkarılmıştır:
[akretion/caisse-ap-ip](https://github.com/akretion/caisse-ap-ip) (GPL) —
hem POS istemcisi hem de resmî terminal simülatörü içerir; bu projedeki mock,
o simülatörün davranışını birebir taşır. Ayrıntılar:
[docs/PROTOCOL.md](docs/PROTOCOL.md).

## Proje yapısı

| Proje | Açıklama |
|---|---|
| `src/CaisseAp.Client` | .NET 8 class library — `CaisseApClient` (işlem başına TCP bağlantı), `CaisseApProtocol` (TAG+LEN+VALUE çerçeveleme, kod tabloları) |
| `src/CaisseAp.Demo` | Konsol demo — ödeme/iade akışı, kart bilgisi çıktısı |
| `src/CaisseAp.MockServer` | Terminal simülatörü (Akretion simülatörünün .NET portu) |
| `tests/CaisseAp.Client.Tests` | xUnit testleri — çerçeveleme, tutar formatı, sonuç çözümü, gerçek TCP tam akış |

## Hızlı başlangıç

```bash
dotnet build
dotnet test

# Terminal 1 — mock terminal (port 5500)
dotnet run --project src/CaisseAp.MockServer

# Terminal 2 — 112.45 tutarında kart ödemesi
dotnet run --project src/CaisseAp.Demo -- localhost:5500 112.45

# Senaryolar: .99 → müşteri vazgeçti, .98 → kart reddedildi, negatif → iade
dotnet run --project src/CaisseAp.Demo -- localhost:5500 9.99
```

Gerçek terminalle (terminalde Caisse-AP over IP etkin olmalı; yaygın port 8888):

```bash
dotnet run --project src/CaisseAp.Demo -- 192.168.1.90:8888 112.45
```

## Kütüphane kullanımı

```csharp
using CaisseAp.Client;

var client = new CaisseApClient(new CaisseApClientOptions
{
    Host = "192.168.1.90",
    Port = 8888,
    CaisseNumber = "01",
    CurrencyNumeric = "978",   // EUR; TRY için "949"
});

var result = await client.PayAsync(112.45m);   // negatif tutar = iade (CD=1)

if (result.Approved)
    Console.WriteLine($"Onay: {result.AuthorizationNumber}, kart: {result.MaskedCardNumber}");
else
    Console.WriteLine($"Başarısız: {result.FailureReason}");
```

`PayAsync` bloklayıcıdır: yanıt, müşteri kartı okutup işlem bitene kadar gelmez
(varsayılan bekleme 180 sn — referans istemciyle aynı). `ImmediateAnswer = true`
(BA=1) ile terminal isteği aldığını hemen bildirir (`result.Acknowledged`).

## Notlar

- Protokolde kimlik doğrulama yoktur — terminal yalnızca yerel ağda kalmalıdır.
- Tutar, para biriminin ondalık kuralına göre tam sayıya çevrilir
  (`112.45 → "11245"`, en az 2, en çok 12 hane).
- Referans istemci her işlem için yeni TCP bağlantısı açar; bu istemci de aynı
  modeli izler (kalıcı bağlantı yönetimi gerekmez).
- Kart numarası maskeli döner (`497010######1234`) — PCI kapsamında hassas veri
  saklamayın; sonuç nesnesini loglarken dikkat edin.
