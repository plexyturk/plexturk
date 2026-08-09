# Nakit Cihazı Simülatörü + POS Demo (.NET 8, web)

Daha önce yazdığımız dört nakit cihazı entegrasyonunu (**CashDro, Glory,
Cashmatic, Cashlogy**) uçtan uca denemek için iki web uygulaması:

| Uygulama | Adres | Rolü |
|---|---|---|
| **POS Demo** | http://localhost:5600 | Kasiyer tarafı: cihaz seç, tutar gönder, sonucu izle |
| **Cihaz Simülatörü** | http://localhost:5601 | Cihaz tarafı: görsel ekran, para atma, arıza senaryoları |

İkisi arasında **gerçek protokol** akar. Demo hiçbir kestirme yol kullanmaz;
`CashdroClient`, `GloryClient`, `CashmaticClient` ve `CashlogyClient`
sınıflarının ta kendisini çağırır. Simülatör de bu protokollerin cihaz
tarafını konuşur:

```
POS Demo (tarayıcı) ──SSE──► POS sunucusu ──gerçek protokol──► Simülatör sunucusu ──SSE──► Simülatör (tarayıcı)
                                  │                                    │
                          CashdroClient                   HTTP GET /Cashdro3WS/index.php
                          GloryClient                     WebSocket /socket.io/ + XML
                          CashmaticClient                 REST /api/... + Bearer token
                          CashlogyClient                  TCP 5602, '#' ayraçlı ASCII
```

Yani ekranda gördüğünüz şey ile telden geçen şey aynıdır: gerçek cihaz
takıldığında POS tarafındaki kod hiç değişmeden çalışır.

## Çalıştırma

```bash
dotnet build
dotnet test

# Terminal 1 — cihaz simülatörü (HTTP 5601 + Cashlogy TCP 5602)
dotnet run --project src/PosSim.Device

# Terminal 2 — POS demo (5600)
dotnet run --project src/PosSim.Demo
```

Tarayıcıda ikisini yan yana açın: soldan tutar gönderin, sağda cihazın parayı
sayışını izleyin.

## Nasıl kullanılır

1. **POS Demo'da** cihazı seçin, tuş takımından tutarı girin, `ÖDEMEYİ BAŞLAT`.
2. **Simülatör** o cihazın sekmesine kendiliğinden geçer, ekranda tutar belirir.
3. Sağdaki kupür tuşlarına basarak **müşteri rolünü** siz oynarsınız.
4. Yeterli para atılınca cihaz sayar, para üstünü kupür kupür hesaplar ve verir.
5. Sonuç anında POS'a döner: alınan tutar, para üstü, varsa verilemeyen fark.

## Cihaz ekranları

Her cihaz kendi karakterinde görünür — marka rengi, model etiketi, kasa
envanteri ve protokol akışı ayrı ayrı. Ekranda durum satırı, saat, bağlantı
ledi, işlem sırasında akan noktalar ve ilerleme çubuğu bulunur; atılan para
yuvaya doğru uçar, para üstü haznesine kupürler tek tek düşer.

**Protokol farkları ekrana yansır** — dört cihazın en öğretici yanı budur:

| Cihaz | POS durumu nasıl öğrenir | Demo ekranında görünen |
|---|---|---|
| CashDro | `askOperation` ile sürekli yoklar | Yoklama satırları log'da akar |
| Glory | Cihaz `StatusChangeEvent` iter | WAITING_PAYMENT → COUNTING → DISPENSING |
| Cashmatic | `ActiveTransaction` ile yoklar | `inserted` alanı canlı büyür |
| Cashlogy | **Ara durum yoktur** | POS tek yanıt gelene kadar kör bekler |

## Senaryolar

ZVT-700 simülatöründeki karar modları ve arıza senaryolarının nakit cihazı
karşılıkları:

**Müşteri davranışı**
- **Manuel** — parayı kupür tuşlarıyla siz atarsınız
- **Otomatik** — müşteri tutarı karşılayan parayı kendiliğinden atar
- **Rastgele** — rastgele kupürler, rastgele gecikmeler

**Tempo** — adım başına 50–2000 ms. 600 ms gerçek cihaz hızına yakındır;
sola çekerek testleri hızlandırır, sağa çekerek sunum için yavaşlatırsınız.

**Arıza senaryoları**

| Senaryo | Ne olur | Protokolde karşılığı |
|---|---|---|
| Para üstü yetersiz | Kasada küçük kupür kalmaz, para üstü eksik verilir | Glory `CHANGE_SHORTAGE` (10), Cashmatic `notDispensed`, CashDro'da POS farkı kendi hesaplar |
| İlk banknot okunamasın | Banknot geri verilir, müşteri tekrar dener | Sayılmaz, akış kaldığı yerden sürer |
| Sayımda cihaz sıkışsın | İşlem arızayla biter | Glory `DEVICE_ERROR` (100), Cashlogy `#WR:ERROR#` |
| Oturum/token düşsün | Oturum bir kez düşer, istemci kendini toparlar | Glory `SESSION_TIMEOUT` (22) → `openSession` + tekrar; Cashmatic 401 → yeniden `Login`. CashDro ve Cashlogy'de bu kavram yok — kutu pasif |

Ayrıca cihaz tarafından: **işlemi iptal et** (atılan para iade edilir),
**arıza ver**, **kasayı doldur**, **boşta duruma al**.

İptal davranışı da cihaza göre değişir: Glory'de POS `ChangeCancelRequest`
gönderir, CashDro'da `finishOperation`, Cashmatic'te `CancelPayment` —
Cashlogy'de ise POS'tan iptal komutu yoktur, iptal cihazın kendi ekranından
yapılmalıdır.

## Proje yapısı

| Proje | Açıklama |
|---|---|
| `src/PosSim.Core` | Kupürler, kasa envanteri, para üstü algoritması, oturum durum makinesi, arıza ayarları |
| `src/PosSim.Device` | Simülatör: dört protokolün cihaz tarafı + görsel arayüz (SSE ile canlı) |
| `src/PosSim.Demo` | POS demo: gerçek istemci kütüphaneleriyle ödeme yürütür |
| `tests/PosSim.Tests` | Para üstü algoritması, envanter hareketi ve durum makinesi testleri |

`PosSim.Demo`, kardeş klasörlerdeki istemci projelerine proje referansı verir
(`../../../CashDro/src/CashDro.Client` vb.) — kod kopyalanmaz.

## Notlar

- Para üstü, gerçek cihazlardaki gibi büyükten küçüğe açgözlü dağıtılır;
  kupür yetmezse kalan tutar "verilemeyen" olarak raporlanır.
- Atılan para kasaya girer, verilen para üstü kasadan düşer — envanter
  ekranda canlı değişir.
- Portlar ortam değişkenleriyle değiştirilebilir: `POSSIM_DEMO_PORT`,
  `POSSIM_DEVICE_PORT`, `POSSIM_CASHLOGY_PORT`.
