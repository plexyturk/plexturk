/**
 * Yatay hareket vektörü. Bileşen içinde kalınca test edilemiyordu ve
 * sağ vektörü ters yazıldığı için A/D yer değiştirmişti — buraya taşındı.
 */

export type Planar = { x: number; z: number };

/** Kameranın yatay ileri yönünden sağ yönü türetir: right = forward × up. */
export function rightVector(forward: Planar): Planar {
  return { x: -forward.z, z: forward.x };
}

export function normalizePlanar(v: Planar): Planar {
  const len = Math.hypot(v.x, v.z);
  if (len < 1e-8) return { x: 0, z: 0 };
  return { x: v.x / len, z: v.z / len };
}

/**
 * ix: sağ (+1) / sol (-1), iz: ileri (+1) / geri (-1).
 * Çapraz hareket hızlandırmasın diye sonuç normalize edilip hıza ölçeklenir.
 */
export function desiredVelocity(
  forward: Planar,
  ix: number,
  iz: number,
  speed: number,
): Planar {
  const f = normalizePlanar(forward);
  const r = rightVector(f);
  const raw = { x: f.x * iz + r.x * ix, z: f.z * iz + r.z * ix };
  const dir = normalizePlanar(raw);
  return { x: dir.x * speed, z: dir.z * speed };
}
