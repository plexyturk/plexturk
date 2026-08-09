# Cashdro3WS Protokolü

Kaynak: Odoo/OCA `pos_cashdro` modülü (AGPL-3, açık kaynak) üzerinden tersine
mühendislik. Resmî ve eksiksiz referans, Azkoyen/CashDro'dan NDA ile alınan
"CashDro Integration Document"tır.

## Genel

- Tüm çağrılar **HTTPS GET**; parametreler query string'de taşınır
  (cihaz güvenli POST çağrılarını desteklemez).
- Kimlik doğrulama: her çağrıda `name` ve `password` query parametresi.
  İmza/hash yoktur → cihaz yerel ağda tutulmalıdır.
- Cihazda Web Integration açık olmalı:
  `https://<ip>/Cashdro3Web/#/login` → Configuration → General parameters →
  Web Integration → **Enable HTTP**.

URL iskeleti:

```
https://<IP>/Cashdro3WS/index.php?name=<user>&password=<pass>&operation=<op>&...
```

## Satış akışı (4 adım)

| Adım | `operation` | Ek parametreler | Döner |
|---|---|---|---|
| 1. Başlat | `startOperation` | `type=4`, `posid=pos-<id>`, `posuser=<id>`, `parameters=<url-encoded JSON>` | `operationId` |
| 2. Onayla | `acknowledgeOperationId` | `operationId` | ack |
| 3. Sorgula | `askOperation` | `operationId` | JSON: `state`, `totalin`, `totalout` |
| 4. Bitir/İptal | `finishOperation` | `type=2`, `operationId` | — |

### 1. startOperation

- `type=4` = satış operasyonu.
- `parameters` = URL-encode edilmiş JSON: `{"amount": 1250}`.
- **Tutar tam sayıdır** (kuruş/cent): `€12,50 → 1250`. Odoo kodu
  `Math.round(amount * 100)` uygular; yuvarlama yapılmazsa floating-point
  artıkları cihazın reddetmesine yol açar.

### 3. askOperation (polling)

Yanıt JSON'ında `response.data.operation` nesnesi:

- `state` — `"F"` = Finished. `"F"` gelene kadar aralıklarla (ör. 500 ms)
  tekrar sorgulanır.
- `totalin` — müşterinin attığı toplam (tam sayı, `/100` ile para birimine
  çevrilir).
- `totalout` — verilen para üstü.

### 4. finishOperation

`type=2` ile operasyon sonlandırılır/iptal edilir; müşterinin o ana kadar
attığı para iade edilir.

## Bilinmeyenler (resmî doküman gerektirir)

- `type` kodlarının tam listesi (para yükleme/boşaltma, fill/empty, gün sonu).
- `state` kodlarının tam listesi (`F` dışındakiler).
- Hata/response kodlarının tam listesi.

## Diğer entegrasyon yolu

`CashDro.exe` dosya-tabanlı entegrasyon (eski POS'lar için): ortak klasöre
satış dosyası yazılır, sonuç dosyası geri okunur. Açık manuel:
<https://www.cashdro.com/downloads/Manual_CashDro.exe_for_CD3_and_CD5.pdf>.
Modern .NET projeleri için önerilmez.
