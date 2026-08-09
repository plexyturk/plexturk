# Cashmatic REST API Protokolü

Kaynaklar (iki bağımsız açık implementasyon, birbirini doğruluyor):
- Odoo Community `pos_cashmatic` modülü (LGPL) — `odoo/odoo` reposunda
  `addons/pos_cashmatic/static/src/cashmatic_service.js`
- `marelsrl/cashmatic-api` (JavaScript) — ek endpoint'lerin listesi buradan

## Genel

- Cihaza doğrudan bağlantı: **HTTPS port 50301** (self-signed sertifika)
  veya **HTTP port 80**.
- **Tüm çağrılar POST**, gövde JSON, `Content-Type: application/json`.
- Yanıt zarfı her zaman aynı:

```json
{ "code": 0, "message": "", "data": { ... } }
```

`code != 0` → hata; `message` insan-okur açıklama. Odoo istek başına 5 sn
zaman aşımı kullanır.

## Kimlik doğrulama

| Endpoint | Gövde | Döner |
|---|---|---|
| `POST /api/user/Login` | `{"username","password"}` | `data.token` (Bearer) |
| `POST /api/user/RenewToken` | `{}` (Bearer başlıklı) | yeni `data.token` |

Token `Authorization: Bearer <token>` başlığıyla taşınır. Strateji (Odoo):
her işlem öncesi RenewToken dene → başarısızsa Login. HTTP **401/403**
dönerse token düşmüştür → yeniden login olup kaldığın yerden devam et.

## Ödeme akışı

| Adım | Endpoint | Gövde / Yanıt |
|---|---|---|
| 1. Başlat | `POST /api/transaction/StartPayment` | `{"amount": 1250, "reference": "FIS-123"}` — tutar **tam sayı kuruş** |
| 2. Polling | `POST /api/device/ActiveTransaction` | `data.operation` ("payment" → devam, **"idle"** → bitti), `data.inserted`, `data.dispensed` (anlık, kuruş). Odoo ~200 ms aralıkla sorgular |
| 3. Sonuç | `POST /api/device/LastTransaction` | `data.notDispensed` — cihazın **veremediği** para üstü (>0 ise kasiyer elden vermeli), ayrıca `inserted`/`dispensed` |
| İptal | `POST /api/transaction/CancelPayment` | `{}` — atılan para iade edilir, akış idle'a döner |

Para çekme (iade/negatif satır): `POST /api/transaction/StartWithdrawal`
(`{"amount","reference"}`) + aynı polling.

## Diğer endpoint'ler (marelsrl/cashmatic-api'den)

| Endpoint | Amaç |
|---|---|
| `POST /api/device/GetDeviceInfo` | Model, seri no, firmware |
| `POST /api/device/AllLevels` | Kasadaki kupür seviyeleri |
| `POST /api/transaction/StartRefill` / `StopRefill` | Kasaya para yükleme |
| `POST /api/transaction/StartEmptyCashboxNotes` | Kasa boşaltma |
| `POST /api/transaction/CommitPayment` | Ödeme onayı (bazı akışlarda) |
| `POST /api/report/GetTransactions` | İşlem raporu |
| `POST /api/user/Details` | Oturum kullanıcı bilgisi |
| `POST /api/utility/Reboot` / `Poweroff` | Cihaz yeniden başlatma/kapatma |

## Üç cihazın karşılaştırması

| | CashDro | Glory CI | Cashmatic |
|---|---|---|---|
| Taşıma | HTTP GET + query string | WebSocket (socket.io) + XML | REST/JSON POST |
| Kimlik | user/pass her istekte query'de | login eventi + session | Bearer token + renew |
| Durum takibi | polling (`askOperation`) | cihaz push eder (`StatusChangeEvent`) | polling (`ActiveTransaction`) |
| Para üstü verilemedi | — | `CHANGE_SHORTAGE` sonucu | `notDispensed` alanı |
| Port | 443 (Cashdro3WS) | 3000/3001 | 50301/80 |
