# DECISIONS

[BAŞLANGIÇ] değerlerinde yapılan her değişiklik, gerekçesiyle buraya tek satır olarak yazılır.
Şartnamede uygulanamaz bulunan maddeler ve alternatifleri de buraya yazılır.

## Kalibrasyon değişiklikleri

Hepsi **render görüldükten sonra** yapıldı (`shots/01-giris.png` ilk hâli için referans).

- `spotLight.intensity` **18 → 34**: r155+ fiziksel ışık birimleriyle, `decay: 2` ve
  `distance: 9` altında 18 cd duvarı aydınlatmaya yetmiyordu; salon gri okunuyordu.
- `ambientLight.intensity` **0.25 → 0.5**: ışık havuzlarının dışı tamamen ölüydü;
  duvarın sıcak kırık beyaz kimliği ancak bu değerde ortaya çıktı. `exposure`'a dokunulmadı.
- `PALETTE.ceiling` **#1c1a17 → #241f1a**: tavan ekranın üçte birini kaplayan ölü siyah
  bir kama olarak okunuyordu.
- Çerçeve görseli zemini **#141210 → #1d1916**, vignette **0.55 → 0.32**: müze
  aydınlatması altında tuvaller siyah dikdörtgene dönüşüyordu.
- `spotLight.distance` 7 → 9: 7 m'de ışık konisi zemine ulaşmadan sönüyordu.

Değiştirilmeyenler: oda ölçüleri, sınırlar, yürüme hızı, göz yüksekliği, çerçeve ölçüleri,
etkileşim eşikleri (3.0 m / dot 0.75), `toneMappingExposure`, `dpr`, `shadow.mapSize`.

## Şartname notları

**1. Bölüm 4'teki test vektörü kendi eşiğiyle çelişiyordu.**
Şartname `dot ≥ 0.75` diyor (≈41.4° yarı koni), ama test vektörü olarak
`1m/60° → true` veriyordu. 60°'nin dot'u 0.50; bu eşikle `false` olmalı.
→ Karar: eşik `0.75` korundu. Test vektörü düzeltildi: `1m/30° → true`,
`1m/60° → false`, `1m/90° → false`. Eşik gevşetilmedi çünkü 60° koni, karşılıklı
duran iki eserin aynı anda uygun olmasına ve odağın titremesine yol açardı.

**2. Mesafe ve bakış açısı yatay düzlemde (XZ) hesaplanıyor.**
Eserler 1.5 m'de, kamera 1.65 m'de — dikey fark 0.15 m, 3 m eşiğinde anlamsız. Ama
oyuncu esere yakınken yere bakarsa 3B dot düşer ve vurgu titrer. Yatay hesap hem
kararlı hem deterministik test edilebilir. `src/lib/focus.ts` içinde belgelendi.

**3. Escape / pointer lock akışı** şartnamede zaten doğrulanmış hâliyle yazılmıştı;
uygulama buna uyuyor: panel açılırken `exitPointerLock()`, `Escape` yalnızca paneli
kapatıyor, dönüş "tekrar tıkla" ile ve ekranda ipucu var.

**4. Fontlar `next/font` yerine sistem font yığını.**
Şartname `next/font` diyordu; `next/font/google` build sırasında Google'dan font
indirir. "Çalışma zamanında harici ağ isteği yok" kısıtı korunurdu ama build ağa
bağımlı hâle gelirdi. Sistem serif + sans yığını kullanıldı: ne build'de ne çalışma
zamanında ağ isteği var. Serif başlık + sans gövde ayrımı korundu.

**5. drei `<Text>` kullanılmadı.**
troika-three-text varsayılan fontu uzak sunucudan çeker. Finale levhasındaki yazı da
`CanvasTexture`'a çizildi (`src/components/museum/FinaleWall.tsx`).

**6. Birim test sayısı 12–18 yerine 34.**
Şartname üst sınır koymuştu. Aşıldı çünkü geliştirme sırasında iki gerçek hata bulundu
(aşağıya bakınız) ve her biri için regresyon testi eklendi. Testler hâlâ yalnızca sınır
davranışını kapsıyor, kapsam kovalanmadı; toplam süre 0.7 sn.

**7. `window.__museum` salt-okunur durum köprüsü eklendi.**
Şartname "insan eylemi" gerektiren testler istiyordu (10 sn yürü, ekran görüntüsüne bak).
Bunlar bir ajan tarafından doğrulanamaz. Köprü, e2e sürücüsünün kamera konumunu ve odak
durumunu **okumasını** sağlıyor; hiçbir şeyi değiştirmiyor. Sınır testi böylece
"çıkamıyor" iddiası olmaktan çıkıp `x=-3.60, z=14.50` ölçümüne dönüştü.

## Geliştirme sırasında bulunan gerçek hatalar

- **A/D ters çalışıyordu.** Sağ vektör `(forward.z, 0, -forward.x)` yazılmıştı; doğrusu
  `(-forward.z, 0, forward.x)`. Sürüş testinde oyuncunun `KeyA` ile duvara yapışması
  ortaya çıkardı. Mantık `src/lib/movement.ts`'e saf fonksiyon olarak taşındı ve
  8 testle kilitlendi.
- **HUD ortalanmıyordu.** framer-motion animasyon için inline `transform` yazıyor ve
  Tailwind'in `-translate-x-1/2` sınıfını eziyordu. Yatay ortalama animasyon değerine
  (`x: '-50%'`) taşındı.
- **Favicon 404'ü** console'u kirletiyordu; `src/app/icon.svg` eklendi.
