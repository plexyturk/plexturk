# Caisse-AP over IP (Concert) Protokolü

Kaynak: [akretion/caisse-ap-ip](https://github.com/akretion/caisse-ap-ip) (GPL)
— POS istemcisi + terminal simülatörü. Protokolün sahibi Fransız bankacılık
sektörü standartıdır (Concert/Caisse-AP); terminal üreticilerinin (Ingenico,
Verifone) resmî dokümanları eksiksiz referanstır.

## Genel

- POS → terminal **ham TCP** bağlantısı (yaygın port **8888**).
- Her işlem için yeni bağlantı: bağlan → tek telgraf gönder → tek yanıt oku →
  kapat.
- Kimlik doğrulama yok; sonlandırıcı karakter yok.
- BA=0 modunda yanıt, müşteri kartı okutup işlem bitene kadar dönmez
  (referans istemci 180 sn bekler).

## Çerçeveleme

ASCII, ardışık alanlar — her alan:

```
ETİKET(2 karakter) + UZUNLUK(3 hane, sıfır dolgulu) + DEĞER(1-999 karakter)
```

Örnek: `CZ0040300CA00201CB00511245` →
`CZ=0300`, `CA=01`, `CB=11245`.

Telgraf **daima CZ ile başlar**; diğer etiketlerin sırası önemsizdir.
Bütünlük, uzunluk alanları tam tüketilerek doğrulanır (kesik frame'de okumaya
devam edilir).

## İstek etiketleri

| Etiket | Değer | Açıklama |
|---|---|---|
| `CZ` | `0300` | Protokol sürümü (zorunlu, ilk alan) |
| `CJ` | 12 karakter | Concert protokol kimliği |
| `CA` | ör. `01` | Kasa numarası |
| `CE` | `978` | Para birimi ISO 4217 sayısal kodu (EUR 978, TRY 949) |
| `CB` | 2-12 hane | Tutar, tam sayı kuruş (`112.45 → 11245`; kısa değer `0` ile 2 haneye dolgulanır) |
| `CD` | `0`/`1` | İşlem yönü: 0 tahsilat (debit), 1 iade (credit) |
| `BA` | `0`/`1` | 0: yanıt işlem sonunda; 1: anında "istek alındı" yanıtı |
| `CC` | `00C` | (Opsiyonel) çek yazdırma özelliğini kullan |

Zorunlu etiketler: `CZ CJ CA CB CD CE` — eksikse terminal `AE=01 AF=09` döner.

## Yanıt etiketleri

Terminal, isteğin etiketlerini geri yansıtır ve şunları ekler:

| Etiket | Açıklama |
|---|---|
| `AE` | İşlem durumu: **`10` tamamlandı**, `01` yapılmadı, `11` istek alındı (BA=1) |
| `AF` | Başarısızlık nedeni (yalnız AE=01): `11` vazgeçme, `08` zaman aşımı, `04` red, `05` yasak, `09` protokol hatası |
| `CC` | Kullanılan ödeme modu: `001` kart temaslı, `00B` kart temassız, `002` Amex temaslı, `00D` Amex temassız, `00V` ANCV |
| `CI` | Okuma yöntemi: `1` temaslı, `2` temassız |
| `AC` | Otorizasyon/provizyon numarası |
| `AA` | Maskeli kart numarası (`497010######1234`) |
| `AI` | Kart AID'i (`A000000...`) |
| `AB` | Kart son kullanma (YYMM) |
| `CF` | Özel veri alanı |
| `CG` | Üye işyeri sözleşme numarası |

## Örnek alışveriş

İstek (112,45 € tahsilat):

```
CZ0040300CJ012012345678901CA00201CE003978BA0010CD0010CB00511245
```

Başarılı yanıt (öz):

```
... AE00210 CC003001 CI0011 AC006654321 AA016497010######1234 AB0042711 ...
```

## Bilinmeyenler / kapsam dışı

- Bu referans yalnızca ödeme/iade işlemlerini kapsar; gün sonu (télécollecte),
  duplicata, TVA ayrımı gibi ek Caisse-AP mesajları üretici dokümanındadır.
- `CF` özel veri alanının iç yapısı üreticiye özgüdür.
- Terminal tarafında Caisse-AP over IP'nin etkinleştirilmesi (menü/konfig)
  modele göre değişir — üretici dokümanına bakın.
