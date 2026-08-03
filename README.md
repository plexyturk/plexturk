# The Interactive Project Museum

Tek koridorlu, birinci şahıs gezilen bir 3B galeri olarak kurgulanmış portfolyo.
Altı kurgusal proje duvarlarda asılı; yaklaşıp bakınca çerçeve vurgulanıyor, `E` ya da
tıklama detay panelini açıyor. Altısı da incelenince salonun dibindeki iletişim
enstalasyonu aydınlanıyor.

Mobilde 3B sahne hiç yüklenmiyor; aynı altı proje aynı tipografi ve sıcak paletle
2B galeri olarak geliyor.

## Çalıştırma

```bash
npm install
npm run dev        # http://localhost:3000
```

```bash
npm run build && npm run start   # prod
```

## Doğrulama

```bash
npm run lint          # eslint            → 0
npm run typecheck     # tsc --noEmit      → 0
npm run test          # vitest, 34 test   → 0
npm run build         # next build        → 0
npx playwright test   # 6 e2e assert      → 0
```

Gerçek tarayıcıda gezerek ölçüm yapan sürücüler (prod sunucu ayaktayken):

```bash
node tools/tour.mjs    # altı projeyi gezer, finale kapısını ölçer
node tools/drive.mjs   # sınır, odak kapısı, panel ve ilerleme ölçümleri
node tools/audit.mjs   # ışık bütçesi sayımı + mobil ekran görüntüleri
```

## Yayına alma

Vercel adımları ve dağıtım sonrası kontrol listesi: [`DEPLOY.md`](./DEPLOY.md)
Yapılandırma `vercel.json` içinde sabit; ortam değişkeni gerekmiyor.

## Belgeler

Ölçüm sonuçları ve kanıtlar: [`ACCEPTANCE.md`](./ACCEPTANCE.md)
Kalibrasyon ve tasarım kararları: [`DECISIONS.md`](./DECISIONS.md)
Değiştirilemez kısıtlar: [`CONSTRAINTS.md`](./CONSTRAINTS.md)

## Kontroller

| Tuş | İşlev |
|---|---|
| `W A S D` / ok tuşları | hareket |
| fare | bakış (pointer lock) |
| `E` veya tıklama | odaktaki eseri incele |
| `Escape` | paneli kapat |

Pointer lock'ta tarayıcı `Escape`'i kendisi yakalayıp kilidi bırakır — bu engellenemez.
Bu yüzden müzeye dönüş "tekrar tıkla" ile olur ve ekranda ipucu gösterilir.

## Mimari

```
src/
  app/                    layout, sayfa, global stil, icon
  components/
    ExperienceRouter.tsx  cihaz/WebGL tespiti → 3B ya da 2B yol
    museum/               Scene, Gallery, Artwork, FinaleWall, Player
    mobile/MobileGallery  2B galeri (three.js bağımlılığı yok)
    ui/                   ProjectPanel (ortak), Hud, LoadingScreen
  lib/                    saf mantık — collision, focus, movement, museum, artTexture
  store/useMuseum.ts      zustand: odak, panel, ziyaret edilenler
tests/unit/               vitest — saf fonksiyonların sınır davranışı
tests/e2e/                playwright — 6 assert
tools/                    tarayıcıda gezerek ölçüm yapan sürücüler
```

Hareket, çarpışma ve odak kapısı bilerek React/Three dışında, `src/lib` altında saf
fonksiyon olarak duruyor — bileşene gömülü olsalardı test edilemezlerdi.

## Bütçeler

- Sahnede 8 ışık, gölge üreten 3 (çalışan sahneden sayıldı)
- Tek post-processing efekti: bloom
- Harici 3B model ve doku dosyası yok — tüm geometri prosedürel, çerçeve görselleri
  512×512 `CanvasTexture`
- Fizik motoru yok — çarpışma eksen hizalı clamp
- Çalışma zamanında harici ağ isteği yok

## Not

Projeler, roller ve bağlantılar kurgusaldır; telifli görsel kullanılmamıştır.
