# Cashlogy PayGate Protokolü

Kaynak: [AwesomeFoodCoops/posbox-image](https://github.com/AwesomeFoodCoops/posbox-image)
reposundaki `hw_cashlogy/controllers/main.py` (AGPL, Odoo 8 dönemi).
Referans kod eskidir (Python 2, proof-of-concept); resmî ve eksiksiz referans
Azkoyen'in PayGate entegrasyon dokümanıdır.

## Mimari

```
POS (.NET)  ──TCP──▶  PayGate (Windows, Azkoyen yazılımı)  ──USB/seri──▶  Cashlogy cihazı
```

Cihazla doğrudan konuşulmaz; PayGate aradaki tek kapıdır. PayGate'in TCP
dinleme portu konfigürasyondur (sahada yaygın: **8092**).

## Çerçeveleme

- Komut ve yanıtlar `#` ile ayrılmış ASCII alanlardır; telgraf `#` ile başlar
  ve biter. Uzunluk öneki/sonlandırıcı karakter yoktur — yanıt, `#` ile biten
  tek parça olarak okunur.
- Her komut için tek yanıt döner (istek/yanıt çifti). Ödeme yanıtı, müşteri
  işlemi bitirene kadar **gelmez** — soket açık tutulup beklenir.
- Kimlik doğrulama yoktur.

## Komutlar

| Komut | Anlamı |
|---|---|
| `#I#` | Cihazı başlat (bağlantı sonrası ilk komut) |
| `#E#` | Oturumu kapat |
| `#G#1#1#1#1#1#1#1#1#1#1#1#1#1#` | Arka ofis ekranını aç — 13 adet `1`, ekranda aktif olacak butonlar |
| `#C#<opnum>#1#<tutar>#<müşteriEkranı>#15#15#<onayButonu>#1#<enÜstte>#0#0#` | Ödeme başlat |

### Ödeme komutu alanları (`#C#`)

Referans Python format string'i:
`"#C#%s#1#%s#%s#15#15#%s#1#%s#0#0#"`

| Alan | Değer | Açıklama |
|---|---|---|
| `opnum` | ör. `00001` | Operasyon takip numarası |
| sabit | `1` | (Referansta açıklanmamış) |
| `tutar` | tam sayı kuruş | `12.50 → 1250` |
| `müşteriEkranı` | `0`/`1` | Müşteri ekranını göster |
| sabit | `15`, `15` | (Referansta açıklanmamış — muhtemelen zaman aşımı değerleri) |
| `onayButonu` | `0`/`1` | Kasiyerin para üstünü onaylama butonu |
| sabit | `1` | (Referansta açıklanmamış) |
| `enÜstte` | `0`/`1` | PayGate penceresini en üstte tut |
| sabit | `0`, `0` | (Referansta açıklanmamış) |

## Yanıtlar

Biçim: `#WR:<KOD>#<alan1>#<alan2>#<alan3>#<alan4>#`

Referans koddaki birebir örnekler:

| Yanıt | Anlamı (koddaki yorumdan) |
|---|---|
| `#WR:LEVEL#1700#0#0#0#` | Ödeme tamamlandı |
| `#WR:CANCEL#1800#1800#0#0#` | İptal — 18€ atılmış, 18€ iade edilmiş |

Çözümleme: `CANCEL` → alan1 = müşterinin attığı, alan2 = iade edilen.
`LEVEL` → alan1 tahsilatla ilişkili tutar (kod yorumu "Validated (20€ given,
2€ given back)" derken yanıtta 1700 görünür — alanların kesin anlamı referans
koddan tam çıkarılamıyor, aşağıdaki bilinmeyenlere bakın).

## Bilinmeyenler (resmî PayGate dokümanı gerektirir)

- `LEVEL` dışındaki başarı/uyarı kodlarının tam listesi (`WR:` ailesinin tamamı).
- `#C#` komutundaki sabit alanların (1, 15, 15, 1, 0, 0) kesin anlamları.
- `LEVEL` yanıtındaki 4 sayısal alanın kesin anlamları (atılan/iade/eksik ayrımı).
- Para yükleme/boşaltma, envanter sorgusu gibi ek komutlar (arka ofis ekranı
  `#G#` üzerinden manuel yapılıyor olabilir).
- Hata/eşzamanlılık davranışları (PayGate meşgulken ikinci komut vb.).

## Dört cihazın karşılaştırması

| | CashDro | Glory CI | Cashmatic | Cashlogy |
|---|---|---|---|---|
| Muhatap | cihaz | cihaz | cihaz | **PayGate ara yazılımı** |
| Taşıma | HTTP GET | WebSocket+XML | REST/JSON | ham TCP/ASCII |
| Kimlik | query'de user/pass | login eventi | Bearer token | **yok** |
| Durum takibi | polling | push event | polling | **yok — yanıt bloklar** |
| Referans kod kalitesi | üretim (Odoo 19 + OCA) | üretim (Odoo 19) | üretim (Odoo 19) | PoC (Odoo 8) |
