/**
 * Prosedürel çerçeve görselleri. Harici doku dosyası yok [SABİT].
 *
 * Altı varyantın altısı da farklı bir çizim ailesi kullanıyor (bantlar, ızgara,
 * perde, izometrik çizgi, sütun, girişim halkaları) — bakışta ayırt edilebilsinler.
 * Rastgelelik tohumlu: her yeniden yüklemede aynı görsel çıkar.
 */

export const ART_SIZE = 512;

/** Küçük deterministik PRNG (mulberry32). Math.random kullanılmıyor. */
function seeded(seed: number): () => number {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const CANVAS_BG = '#1d1916';

export function paintArtwork(
  ctx: CanvasRenderingContext2D,
  variant: number,
  accent: string,
): void {
  const s = ART_SIZE;
  const rand = seeded(1000 + variant * 977);

  ctx.fillStyle = CANVAS_BG;
  ctx.fillRect(0, 0, s, s);

  switch (variant) {
    case 0:
      horizonBands(ctx, s, accent, rand);
      break;
    case 1:
      nestedGrid(ctx, s, accent, rand);
      break;
    case 2:
      drapedCurtain(ctx, s, accent, rand);
      break;
    case 3:
      isometricStructure(ctx, s, accent, rand);
      break;
    case 4:
      steppedColumns(ctx, s, accent, rand);
      break;
    default:
      interferenceRings(ctx, s, accent, rand);
      break;
  }

  vignette(ctx, s);
}

/** 0 — Ufuk bantları ve güneş diski. */
function horizonBands(
  ctx: CanvasRenderingContext2D,
  s: number,
  accent: string,
  rand: () => number,
) {
  const grad = ctx.createLinearGradient(0, 0, 0, s);
  grad.addColorStop(0, '#241d18');
  grad.addColorStop(0.55, accent);
  grad.addColorStop(1, '#120f0d');
  ctx.fillStyle = grad;
  ctx.fillRect(0, 0, s, s);

  ctx.globalAlpha = 0.5;
  ctx.fillStyle = '#f7efe2';
  ctx.beginPath();
  ctx.arc(s * 0.62, s * 0.5, s * 0.11, 0, Math.PI * 2);
  ctx.fill();

  ctx.globalAlpha = 0.22;
  ctx.strokeStyle = '#0d0b09';
  for (let i = 0; i < 26; i++) {
    const y = s * 0.5 + i * (s * 0.02) + rand() * 3;
    ctx.lineWidth = 1 + rand() * 2.5;
    ctx.beginPath();
    ctx.moveTo(0, y);
    ctx.lineTo(s, y);
    ctx.stroke();
  }

  ctx.globalAlpha = 0.55;
  ctx.strokeStyle = '#f7efe2';
  ctx.lineWidth = 2;
  for (let i = 0; i < 3; i++) {
    ctx.beginPath();
    ctx.moveTo(-20, s * (0.24 + i * 0.05));
    ctx.quadraticCurveTo(s * 0.5, s * (0.1 + i * 0.08), s + 20, s * (0.3 + i * 0.04));
    ctx.stroke();
  }
  ctx.globalAlpha = 1;
}

/** 1 — İç içe kareler ızgarası. */
function nestedGrid(
  ctx: CanvasRenderingContext2D,
  s: number,
  accent: string,
  rand: () => number,
) {
  const cells = 4;
  const cell = s / cells;
  for (let cx = 0; cx < cells; cx++) {
    for (let cy = 0; cy < cells; cy++) {
      const depth = 2 + Math.floor(rand() * 4);
      for (let d = 0; d < depth; d++) {
        const inset = (d + 1) * (cell / (depth + 2));
        ctx.strokeStyle = d % 2 === 0 ? accent : '#f2ede4';
        ctx.globalAlpha = 0.25 + d * 0.13;
        ctx.lineWidth = 1.5;
        ctx.strokeRect(
          cx * cell + inset,
          cy * cell + inset,
          cell - inset * 2,
          cell - inset * 2,
        );
      }
      if (rand() > 0.72) {
        ctx.globalAlpha = 0.5;
        ctx.fillStyle = accent;
        ctx.fillRect(cx * cell + cell * 0.4, cy * cell + cell * 0.4, cell * 0.2, cell * 0.2);
      }
    }
  }
  ctx.globalAlpha = 1;
}

/** 2 — Dökümlü perde çizgileri. */
function drapedCurtain(
  ctx: CanvasRenderingContext2D,
  s: number,
  accent: string,
  rand: () => number,
) {
  const grad = ctx.createLinearGradient(0, 0, s, s);
  grad.addColorStop(0, '#1b1411');
  grad.addColorStop(1, '#2c1f1d');
  ctx.fillStyle = grad;
  ctx.fillRect(0, 0, s, s);

  for (let i = 0; i < 46; i++) {
    const x = (i / 46) * s + rand() * 6;
    const sway = 26 + rand() * 46;
    ctx.strokeStyle = i % 5 === 0 ? '#f2ede4' : accent;
    ctx.globalAlpha = 0.15 + rand() * 0.5;
    ctx.lineWidth = 1 + rand() * 3;
    ctx.beginPath();
    ctx.moveTo(x, -10);
    ctx.bezierCurveTo(x + sway, s * 0.33, x - sway, s * 0.66, x + sway * 0.35, s + 10);
    ctx.stroke();
  }
  ctx.globalAlpha = 1;
}

/** 3 — İzometrik yapı iskeleti. */
function isometricStructure(
  ctx: CanvasRenderingContext2D,
  s: number,
  accent: string,
  rand: () => number,
) {
  ctx.translate(s / 2, s / 2);
  const unit = s * 0.075;
  const iso = (gx: number, gy: number, gz: number): [number, number] => [
    (gx - gy) * unit * 0.87,
    (gx + gy) * unit * 0.5 - gz * unit,
  ];

  for (let i = 0; i < 22; i++) {
    const gx = Math.floor(rand() * 5) - 2;
    const gy = Math.floor(rand() * 5) - 2;
    const h = 1 + Math.floor(rand() * 4);

    const top = iso(gx, gy, h);
    const base = iso(gx, gy, 0);
    ctx.strokeStyle = rand() > 0.5 ? accent : '#f2ede4';
    ctx.globalAlpha = 0.3 + rand() * 0.45;
    ctx.lineWidth = 1.4;

    ctx.beginPath();
    ctx.moveTo(base[0], base[1]);
    ctx.lineTo(top[0], top[1]);
    ctx.stroke();

    // üst yüz eşkenar dörtgeni
    const a = iso(gx, gy, h);
    const b = iso(gx + 1, gy, h);
    const c = iso(gx + 1, gy + 1, h);
    const d = iso(gx, gy + 1, h);
    ctx.beginPath();
    ctx.moveTo(a[0], a[1]);
    ctx.lineTo(b[0], b[1]);
    ctx.lineTo(c[0], c[1]);
    ctx.lineTo(d[0], d[1]);
    ctx.closePath();
    ctx.stroke();
  }
  ctx.globalAlpha = 1;
  ctx.setTransform(1, 0, 0, 1, 0, 0);
}

/** 4 — Basamaklı sütunlar. */
function steppedColumns(
  ctx: CanvasRenderingContext2D,
  s: number,
  accent: string,
  rand: () => number,
) {
  const count = 15;
  const gap = s / count;
  let prev = s * 0.6;

  ctx.strokeStyle = '#3a322b';
  ctx.globalAlpha = 0.5;
  ctx.lineWidth = 1;
  for (let g = 1; g < 5; g++) {
    const y = (g / 5) * s;
    ctx.beginPath();
    ctx.moveTo(0, y);
    ctx.lineTo(s, y);
    ctx.stroke();
  }

  for (let i = 0; i < count; i++) {
    const target = s * (0.2 + rand() * 0.62);
    const h = prev + (target - prev) * 0.65;
    prev = h;
    ctx.globalAlpha = 0.32 + (i / count) * 0.5;
    ctx.fillStyle = accent;
    ctx.fillRect(i * gap + gap * 0.18, s - h, gap * 0.64, h);

    ctx.globalAlpha = 0.85;
    ctx.fillStyle = '#f2ede4';
    ctx.fillRect(i * gap + gap * 0.18, s - h, gap * 0.64, 2.5);
  }
  ctx.globalAlpha = 1;
}

/** 5 — Girişim halkaları. */
function interferenceRings(
  ctx: CanvasRenderingContext2D,
  s: number,
  accent: string,
  rand: () => number,
) {
  const centers = [
    { x: s * 0.36, y: s * 0.42 },
    { x: s * 0.66, y: s * 0.6 },
  ];
  for (const c of centers) {
    for (let r = 6; r < s * 0.72; r += 7) {
      ctx.strokeStyle = r % 14 === 0 ? accent : '#f2ede4';
      ctx.globalAlpha = 0.06 + (1 - r / (s * 0.72)) * 0.4;
      ctx.lineWidth = 1 + rand() * 1.2;
      ctx.beginPath();
      ctx.arc(c.x, c.y, r, 0, Math.PI * 2);
      ctx.stroke();
    }
  }
  ctx.globalAlpha = 0.5;
  ctx.fillStyle = accent;
  ctx.beginPath();
  ctx.arc(centers[0].x, centers[0].y, 7, 0, Math.PI * 2);
  ctx.fill();
  ctx.globalAlpha = 1;
}

function vignette(ctx: CanvasRenderingContext2D, s: number) {
  const grad = ctx.createRadialGradient(s / 2, s / 2, s * 0.25, s / 2, s / 2, s * 0.75);
  grad.addColorStop(0, 'rgba(0,0,0,0)');
  grad.addColorStop(1, 'rgba(0,0,0,0.32)');
  ctx.fillStyle = grad;
  ctx.fillRect(0, 0, s, s);
}

/** Tarayıcıda 512×512 canvas üretip döndürür. CanvasTexture bunu sarar. */
export function createArtCanvas(variant: number, accent: string): HTMLCanvasElement {
  const canvas = document.createElement('canvas');
  canvas.width = ART_SIZE;
  canvas.height = ART_SIZE;
  const ctx = canvas.getContext('2d');
  if (ctx) paintArtwork(ctx, variant, accent);
  return canvas;
}
