# CONSTRAINTS — Interactive Project Museum

İki tür ifade var:

- **[SABİT]** — değiştirilemez.
- **[BAŞLANGIÇ]** — kalibrasyon değeri. Değiştirilebilir, ama her değişiklik gerekçesiyle `DECISIONS.md`'ye yazılır.

## Stack [SABİT]

Next.js (App Router) · TypeScript · React Three Fiber · @react-three/drei · Zustand ·
Tailwind · Framer Motion · Vitest · Playwright.

Zustand kullanılacak — değerlendirme yok.

## Yasaklar [SABİT]

- Fizik motoru yok (rapier/cannon/ammo). Çarpışma = AABB clamp.
- Harici 3D model dosyası yok (`.glb/.gltf/.fbx`). Tüm geometri prosedürel.
- Harici doku dosyası yok. Çerçeve görselleri `CanvasTexture`, ≤512×512.
- Post-processing: yalnızca bloom. DOF/SSAO/vignette/CA/god-rays yok.
- Sahnedeki toplam ışık ≤ 9. Gölge üreten ışık ≤ 3.
- Çalışma zamanında harici ağ isteği yok.

## Kalibrasyon değerleri [BAŞLANGIÇ]

```
Salon        8m × 30m × 4.5m
Zemin        #8a6f52   roughness 0.75  metalness 0
Duvar        #f2ede4   roughness 0.95
Tavan        #1c1a17   roughness 1.0

ambientLight #fff4e6   intensity 0.25
eser spotu   #ffd9a0   intensity 18   angle 0.45  penumbra 0.7
                       distance 7     decay 2
odak spotu             intensity 10 (kilitli) → 28 (açık)

toneMapping  ACESFilmic     exposure 1.1
dpr          [1, 1.75]      shadow.mapSize 1024

çerçeve      1.6m × 1.1m, kalınlık 0.06m, renk #2b2723
             merkez zeminden 1.5m, duvardan 0.08m çıkıntı
             duvar başına 3 eser, aralık 4m

yürüme hızı  3.2 m/s        kamera yüksekliği 1.65m
sınırlar     x ∈ [-3.6, 3.6]   z ∈ [-14.5, 14.5]
etkileşim    mesafe ≤ 3.0m     dot ≥ 0.75
```

> Three.js r155+ ışık birimleri fizikseldir. `decay: 2` ile bu intensity değerleri
> düşük kalabilir. Sönükse intensity yükseltilir, exposure'a dokunulmaz.

## Atmosfer — serbest alan

Palet 5 rengi aşmaz, tipografi serif başlık + sans gövde. Bunun dışında kompozisyon,
çerçeve görsellerinin tasarımı, geçiş zamanlamaları ve mekân detayları serbest.
Tek ölçülebilir hedef: altı çerçeve görseli birbirinden bakışta ayırt edilebilsin.

## Platform gerçekleri [SABİT]

- Pointer lock aktifken tarayıcı `Escape`'i kendisi yakalar; `preventDefault` işe yaramaz.
  → Panel açılırken lock zaten bırakılmıştır. `Escape` yalnızca paneli kapatır.
  → Müzeye dönüş "tekrar tıkla" ile olur; kullanıcıya ipucu gösterilir.
- `document.pointerLockElement` null iken tıklama YALNIZCA lock başlatır, inspect etmez.
- Mobil/masaüstü tespiti client-side; ilk render nötr iskelet, tespit `useEffect` içinde.

## Öncelik

fonksiyonellik > performans > görsel sadakat.
Bu sıralama [BAŞLANGIÇ] değerlerini değiştirmeye izin verir, [SABİT] kısıtları değiştirmeye izin vermez.
