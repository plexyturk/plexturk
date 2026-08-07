# Glory CASHINFINITY Protokolü

Kaynak: Odoo 19 Community `pos_glory_cash` modülü (LGPL) —
`odoo/odoo` reposunda `addons/pos_glory_cash`. Modül yorumları Glory'nin resmî
**"IF Specification"** dokümanına sayfa referansları verir (p51 ChangeResponse,
p76 Inventory, p198 StatusChangeNotification); eksiksiz referans o dokümandır
(Glory'den NDA ile alınır).

## Taşıma katmanı

WebSocket üzerinden **socket.io (Engine.IO v3)**:

```
ws://<ip>:3000/socket.io/?transport=websocket&EIO=3     (HTTP)
wss://<ip>:3001/socket.io/?transport=websocket&EIO=3    (HTTPS, self-signed)
```

Engine.IO çerçeveleme: metin frame'inin ilk karakteri paket tipi —
`0` open (JSON: `sid`, `pingInterval`), `2` ping, `3` pong, `4` message.
Message'ın ikinci karakteri socket.io tipi: `0` connect, `2` event.
Event gövdesi JSON dizisi: `42["eventAdı", arg1, ...]`.
İstemci `pingInterval` aralığıyla `2` gönderir, sunucu `3` ile yanıtlar.

**Binary frame'ler**: cihaz XML yanıtlarını ham binary frame olarak gönderir
(kontrol karakterleri içerebilir, tek frame'de birden çok kök element olabilir).

## Oturum katmanı (JSON eventleri)

| İstek | Yanıt | Açıklama |
|---|---|---|
| `login request` (user, pass) | `login response` (`ret: 0`, `session_id`) | Erişim kontrolü açıksa |
| `check credential` (session_id?) | `credential ok` / `credential ng` | Her bağlantıda zorunlu |
| `getFunctionSetting` | `sendFunctionSetting` (`FunctionSetting`: `OccupyEnable`, `SessionEnable`, ...) | Cihaz yetenek bayrakları |
| `openSession` | `sendSessionID` (`SessionID`) | `SessionEnable=1` ise |

## XML komut katmanı (bruebox şeması)

Gönderim: `42["xml send", "<XML>\0"]`. Her istek başlığı:

```xml
<ChangeRequest>
  <Id>PosAdı</Id>
  <SeqNo>00000000042</SeqNo>   <!-- 11 hane -->
  <SessionID>SES-1</SessionID> <!-- oturum açıksa -->
  ...
</ChangeRequest>
```

Yanıtların kök elementinde `result` attribute'u bulunur (aşağıdaki kod tablosu).

| İstek | Yanıt | Amaç |
|---|---|---|
| `StatusRequest` (+`RequireVerification type=1`) | `StatusResponse` | Durum + doğrulama gereksinimi |
| `InventoryRequest` (+`Option type=2`) | `InventoryResponse` | Kupür envanteri ("payable") |
| `ChangeRequest` (`Amount` kuruş, `Option type=1`) | `ChangeResponse` | **Ödeme** — Option 1: para üstü yetersizse iptal serbest |
| `ChangeCancelRequest` | `ChangeCancelResponse` | Ödeme iptali |
| `OccupyRequest` / `ReleaseRequest` | `...Response` | Cihazı kilitle/bırak (`OccupyEnable=1` ise her operasyon sarılır) |
| `ResetRequest` | `ResetResponse` | Cihaz sıfırlama |
| `AdjustTimeRequest` (`Date`, `Time`) | `AdjustTimeResponse` | Saat senkronu |
| `CollectRequest` (+`RequireVerification type=N`) | `CollectResponse` | Doğrulama/toplama |

### ChangeResponse içeriği

```xml
<ChangeResponse result="0">
  <TransactionId>123456</TransactionId>
  <Cash type="1">   <!-- müşterinin attığı -->
    <Denomination fv="1000"><Piece>2</Piece><Status>2</Status></Denomination>
  </Cash>
  <Cash type="2">   <!-- verilen para üstü -->
    <Denomination fv="500"><Piece>1</Piece><Status>2</Status></Denomination>
  </Cash>
</ChangeResponse>
```

Toplam = Σ (`fv` × `Piece`). Envanterde `Cash type="4"` dağıtılabilir nakittir.

### Cihazın push ettiği eventler (binary XML)

- `StatusChangeEvent` — `<Status>` kodu; `COUNTING` (4) sırasında `<Amount>`
  o ana kadar atılan tutarı verir. **Polling gerekmez.**
- `InventoryResponse` — envanter değişimleri kendiliğinden gelir.
- `SpecialDeviceError` — `<ErrorMessage>` ile donanım hatası.

## Kod tabloları

**result** (p51): 0 SUCCESS, 1 CANCEL, 2 RESET, 3 OCCUPIED_BY_OTHER,
4 OCCUPATION_NOT_AVAILABLE, 5 NOT_OCCUPIED, 6 DESIGNATION_SHORTAGE,
9 CANCEL_CHANGE_SHORTAGE, 10 CHANGE_SHORTAGE, 11 EXCLUSIVE_ERROR,
12 CHANGE_INCONSISTENCY, 13 AUTO_RECOVERY_FAILURE, 15 USER_AUTHENTICATION_FAILURE,
16 NUMBER_OF_SESSION_OVER, 17 OCCUPIED_BY_SELF, 20 SESSION_NOT_AVAILABLE,
21 INVALID_SESSION, 22 SESSION_TIMEOUT, 26 MANUAL_DEPOSIT_DISAGREEMENT,
32 VERIFY_COLLECT_FAILED, 33 ILLEGAL_DENOMINATION, 34 STACKER_CAPACITY_SHORTAGE,
35 CI_SERVER_COMMUNICATION_ERROR, 36 NUMBER_OF_REGISTRATION_OVER,
40 INVALID_CASSETTE_NUMBER, 41 IMPROPER_CASSETTE, 43 EXCHANGE_RATE_ERROR,
44 COUNTED_CATEGORY_2_3, 45 UPPER_LIMIT_AMOUNT_OVER, 46 PASSWORD_EXPIRED,
96 DUPLICATE_TRANSACTION, 98 PARAMETER_ERROR, 99 PROGRAM_ERROR, 100 DEVICE_ERROR.

**Durumlar** (p198): 0 INITIALIZING, 1 IDLE, 2 STARTING_PAYMENT,
3 WAITING_PAYMENT, 4 COUNTING, 5 DISPENSING, 6 WAITING_CASH_IN_REMOVE,
7 WAITING_CASH_OUT_REMOVE, 8 RESETTING, 9 CANCELLING, 10 CALCULATING_CHANGE,
11 DEPOSIT_CANCEL, 12 COLLECTING, 13 ERROR, 16 WAITING_REPLENISHMENT,
17 COUNTING_REPLENISHMENT, 30 WAITING_ERROR_RECOVERY, ... (tam liste
`GloryConstants.cs` içinde).

**Kupür durumu** (p77): 0 EMPTY, 1 NEAR_EMPTY, 2 EXIST, 3 NEAR_FULL, 4 FULL,
21 MISSING, 22 NA.

**Doğrulama** (`StatusResponse` → `RequireVerify*` elementleri, `devid` 1=banknot
2=bozuk, `val=1` gerekli): banknot+bozuk → `CollectRequest type=1`, sadece
banknot → 2, sadece bozuk → 3.

## Oturum yenileme

`SESSION_TIMEOUT` (22) veya `INVALID_SESSION` (21) dönerse: `openSession` ile
yeni `SessionID` alınır ve istek **bir kez** tekrarlanır.
