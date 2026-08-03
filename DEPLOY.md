# Yayına alma (Vercel)

Proje bir standart Next.js App Router uygulaması; özel bir sunucu, veritabanı, ortam
değişkeni ya da harici servis gerektirmiyor. Çalışma zamanında hiçbir dış isteğe
çıkmıyor, bu yüzden yapılandırma minimum.

`vercel.json` şunu sabitliyor:

| Alan | Değer | Neden |
|---|---|---|
| `framework` | `nextjs` | otomatik algılamaya bırakılmıyor |
| `installCommand` | `npm ci` | lock dosyasına birebir kurulum |
| `regions` | `fra1` | Frankfurt — hedef kitleye en yakın |
| `PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD` | `1` | build sırasında tarayıcı indirilmesin |
| `NEXT_TELEMETRY_DISABLED` | `1` | build çıktısı temiz kalsın |

## A) Panelden (en kısa yol)

1. https://vercel.com/new adresine gidin, GitHub hesabınızı bağlayın.
2. `plexyturk/plexturk` deposunu seçin.
3. **Branch** olarak `claude/3d-portfolio-museum-p428qw` seçin.
4. Diğer alanlara dokunmayın — `vercel.json` zaten dolduruyor. **Deploy**.

Ortam değişkeni **gerekmiyor**; ekran boş kalacak, bu normal.

## B) CLI ile

```bash
npm i -g vercel
vercel login
vercel link          # projeyi hesabınıza bağlar
vercel               # preview dağıtımı
vercel --prod        # production dağıtımı
```

## Yayından önce çalıştırılacak kontrol

```bash
npm run lint && npm run typecheck && npm run test && npm run build
```

Dördü de `0` dönmeden dağıtım yapmayın. E2E'yi de koşmak isterseniz prod sunucusu
gerekir:

```bash
npm run build && npm run start &   # 3000 portunda
npx playwright test
```

## Dağıtım sonrası kontrol listesi

- [ ] Masaüstü tarayıcıda 3B sahne açılıyor, tuvale tıklayınca pointer lock giriyor
- [ ] Telefonda 2B galeri geliyor ve `canvas` (3B) yüklenmiyor
- [ ] Tarayıcı konsolu temiz
- [ ] `/icon.svg` 200 dönüyor (favicon 404'ü yok)

## Bilinen davranış

Pointer lock **güvenli bağlam** (HTTPS veya localhost) gerektirir. Vercel zaten HTTPS
sunar; düz HTTP üzerinden servis edilen bir kopyada fare bakışı çalışmaz.
