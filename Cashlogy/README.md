# Cashlogy Entegrasyonu (.NET 8)

İspanyol **Azkoyen** firmasının **Cashlogy** otomatik nakit çekmeceleri
(POS1500, POS1000 vb.) için POS entegrasyonu.

**Önemli mimari fark:** CashDro/Glory/Cashmatic'in aksine Cashlogy'de cihazın
kendisiyle değil, cihazı yöneten ve Windows üzerinde çalışan **PayGate** ara
yazılımıyla konuşulur. Protokol, PayGate'in dinlediği TCP porta gönderilen
`#` ayraçlı ASCII komutlardır (yaygın varsayılan port 8092; PayGate
konfigürasyonundan değişir).

Protokol, açık kaynak referanstan çıkarılmıştır:
[AwesomeFoodCoops/posbox-image](https://github.com/AwesomeFoodCoops/posbox-image)
→ `hw_cashlogy` modülü (AGPL, Odoo 8 dönemi). Referans kod eski ve
proof-of-concept seviyesindedir; sahaya çıkmadan önce Azkoyen'in resmî PayGate
dokümantasyonuyla doğrulama önerilir — ayrıntılar ve bilinmeyenler:
[docs/PROTOCOL.md](docs/PROTOCOL.md).

## Proje yapısı

| Proje | Açıklama |
|---|---|
| `src/Cashlogy.Client` | .NET 8 class library — `CashlogyClient` (TCP komut/yanıt akışı), `CashlogyProtocol` (telgraf kurma/çözme) |
| `src/Cashlogy.Demo` | Konsol demo — bağlantı + init + tam satış akışı |
| `src/Cashlogy.MockServer` | PayGate'i taklit eden mock TCP sunucu |
| `tests/Cashlogy.Client.Tests` | xUnit testleri — telgraf formatı, yanıt çözümü ve gerçek TCP üzerinden tam akış |

## Hızlı başlangıç

```bash
dotnet build
dotnet test

# Terminal 1 — mock PayGate (port 5400)
dotnet run --project src/Cashlogy.MockServer

# Terminal 2 — 12.50 tutarında satış
dotnet run --project src/Cashlogy.Demo -- localhost:5400 12.50

# İptal senaryosu: tutarı .99 ile bitirin
dotnet run --project src/Cashlogy.Demo -- localhost:5400 9.99
```

Gerçek PayGate ile:

```bash
dotnet run --project src/Cashlogy.Demo -- 192.168.1.80:8092 12.50
```

## Kütüphane kullanımı

```csharp
using Cashlogy.Client;

await using var client = new CashlogyClient(new CashlogyClientOptions
{
    Host = "192.168.1.80",  // PayGate'in çalıştığı makine
    Port = 8092,
});

await client.ConnectAsync();          // TCP bağlan + #I# init

var result = await client.PayAsync(12.50m, operationNumber: "00042",
    new CashlogyPaymentOptions { DisplayAcceptButton = true });

if (result.Completed)
    Console.WriteLine($"Tahsil edildi: {result.Amount1}");   // #WR:LEVEL#...
else
    Console.WriteLine($"İptal — atılan {result.Amount1}, iade {result.Amount2}"); // #WR:CANCEL#...

await client.ShowBackofficeAsync();   // sayım/boşaltma ekranı (#G#)
```

`PayAsync` bloklayıcıdır: PayGate yanıtı, müşteri parayı atana ya da işlemi
iptal edene kadar gelmez (varsayılan bekleme sınırı 10 dakika).

## Güvenlik ve dikkat notları

- PayGate bağlantısında kimlik doğrulama yoktur — makine **yalnızca yerel
  ağda** kalmalıdır.
- Tutarlar tam sayı kuruş/cent gönderilir (`12.50 → 1250`).
- Bu entegrasyon PayGate ara yazılımına bağımlıdır: PayGate kapalıysa cihazla
  hiçbir iletişim kurulamaz. Üretimde bağlantı kopması/yeniden bağlanma
  senaryolarını POS tarafında ele alın.
