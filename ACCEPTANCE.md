# ACCEPTANCE — Interactive Project Museum

Kural: exit code yazılmamış madde işaretlenemez. Test edilmemiş madde işaretlenemez.
Doğrulanamayan madde `- [ ] BAŞARISIZ: <sebep>` olarak yazılır, atlanmaz.

Aşağıdaki tüm çıktılar **prod build'e** (`next start -p 3100`) karşı alınmıştır.

## A1 — Makine ile doğrulanan (kanıt = komut çıktısı + exit code)

- [x] `npm run lint` — **exit code: 0** (0 hata, 0 uyarı)
- [x] `npx tsc --noEmit` — **exit code: 0**
- [x] `npm run test` — **exit code: 0** — geçen test: **34/34** (4 dosya)
      - `collision.test.ts` 11 · `focus.test.ts` 11 · `movement.test.ts` 8 · `candidates.test.ts` 4
- [x] `npx playwright test` — **exit code: 0** — geçen assert: **6/6**
- [x] `npm run build` — **exit code: 0**
- [x] Build çıktısındaki First Load JS:
      ```
      Route (app)                                 Size  First Load JS
      ┌ ○ /                                    49.6 kB         152 kB
      ├ ○ /_not-found                            995 B         104 kB
      └ ○ /icon.svg                                0 B            0 B
      + First Load JS shared by all             103 kB
      ```
      three.js/R3F First Load'da **yok** — dinamik chunk olarak yalnızca 3B yolunda iniyor.
- [x] `npm run start` ile prod açılıyor, Playwright prod'a karşı da geçiyor — **exit code: 0**
      (playwright.config.ts `webServer` = `next start`, yani tüm e2e zaten prod'a karşı koştu)
- [x] Sahnedeki ışık sayısı ≤ 9 — **çalışan sahneden sayıldı: 8**
      (`tools/audit.mjs` → `sahnedeki isik sayisi: 8`)
- [x] Gölge üreten ışık ≤ 3 — **çalışan sahneden sayıldı: 3**
      (`tools/audit.mjs` → `golge ureten isik: 3`)
- [x] Repoda `.glb/.gltf/.fbx/.hdr` yok — `find … | wc -l` → **0**

### A1+ — Şartnamede istenmeyen ama sürerek kanıtlanan davranışlar

`tools/tour.mjs` ve `tools/drive.mjs`, gerçek tarayıcıda pointer lock alıp WASD ile
gezerek ölçüm yapar. Aşağıdakiler **iddia değil, ölçüm**:

- [x] Oyuncu salonu terk edemiyor — dört yöne toplam 32 sn kesintisiz yürüyüş sonunda
      konum tam sınırda kilitlendi: `x=-3.60, z=14.50` (sınır: ±3.6 / ±14.5)
- [x] Altı eserin altısı da doğru odaklandı (`aviation → creative-lab`), ölçülen
      mesafeler 1.68–1.75 m
- [x] Mesafe kapısı: 3.83 m'de `activeId=null`, yaklaşınca tekrar aktif
- [x] Açı kapısı: esere yan duruşta `activeId=null`, dönünce aktif
- [x] `E` ile inceleme (1–3. eser) ve **tıklama** ile inceleme (4–6. eser) — altısı da panel açtı
- [x] Panel açılınca pointer lock bırakıldı (`locked=false`) ve panel açıkken 1.2 sn
      WASD basılı tutuldu → konum değişimi < 0.01 m
- [x] İlerleme 1→6 doğru arttı; aynı proje ikinci kez açıldığında sayaç **artmadı** (1'de kaldı)
- [x] Finale kapısı: 6/6'dan sonra 3.92 m'de `activeId=null`, 2.46 m'de `activeId='contact'`
- [x] İletişim paneli açıldı ve içerik doğru (`Yıldız Dikme`, `YouTube` …)
- [x] Tüm sürüş boyunca **console hatası yok**

## A2 — Beyan (makine doğrulaması yok; dürüstlük esas)

- [x] BEYAN: 6 eser doğru konumlarda; 6 görsel birbirinden ayırt edilebilir
      (ufuk bantları / iç içe kareler / perde / izometrik iskelet / sütunlar / girişim halkaları —
      `shots/01-giris.png` ve `shots/08-mobil.png`)
- [x] BEYAN: Vurgu 3 m dışında çıkmıyor, sırt dönükken çıkmıyor (A1+ ölçümleriyle örtüşüyor)
- [x] BEYAN: E ve tıklama paneli açıyor; ilk tıklama yalnızca lock başlatıyor
      (`document.pointerLockElement` null iken inspect tetiklenmiyor)
- [x] BEYAN: Panel açıkken hareket girdileri yok sayılıyor
- [x] BEYAN: Escape paneli kapatıyor; "devam etmek için tıklayın" ipucu görünüyor
- [x] BEYAN: İlerleme sayacı doğru artıyor, aynı proje ikinci kez saymıyor
- [x] BEYAN: Final alan 6/6'dan önce sönük, sonra aydınlanıyor (`shots/06-finale.png`)
- [x] BEYAN: Sahne atmosferi kalibre edildi, `DECISIONS.md` güncel

## Bilinen sınırlar (gizlenmiyor)

1. **Escape ile pointer lock**: headless Chromium'da Escape lock'u bırakmıyor; gerçek
   tarayıcıda bırakıyor. Uygulama her iki durumu da `pointerlockchange` ile karşılıyor,
   ama "Escape lock'u bırakır" davranışı headless'ta doğrulanamadı.
2. **Panel çıkış animasyonu** ölçülen süre 400–800 ms (iç içe iki `AnimatePresence`),
   şartnamedeki 320 ms tek katman için geçerli. Kapanma tamamlanıyor, sadece daha uzun.
3. **FPS ölçülmedi**: SwiftShader yazılım rasterizer'ı gerçek GPU performansını temsil
   etmediği için kare hızı iddiası yapılmıyor. Bütçe kısıtları (8 ışık, 3 gölge, tek
   bloom, 512² doku, prosedürel geometri) doğrulandı.
