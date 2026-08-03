import type { AABB, Bounds, Vec3 } from './types';

/**
 * Oyuncuyu salonun içinde tutar. Fizik motoru yok — sadece eksen hizalı clamp.
 *
 * Sıra önemli: önce oda sınırlarına clamp, sonra engellerden dışarı it. Ters
 * sırada engelden itilen oyuncu duvarın dışına taşabilir.
 */
export function clampToRoom(pos: Vec3, bounds: Bounds, obstacles: AABB[] = []): Vec3 {
  let x = clamp(pos.x, bounds.minX, bounds.maxX);
  let z = clamp(pos.z, bounds.minZ, bounds.maxZ);

  for (const box of obstacles) {
    if (x <= box.minX || x >= box.maxX || z <= box.minZ || z >= box.maxZ) continue;

    // Kutunun içindeyiz: en kısa kaçış eksenini seç ve o yönden dışarı it.
    const toLeft = x - box.minX;
    const toRight = box.maxX - x;
    const toBack = z - box.minZ;
    const toFront = box.maxZ - z;
    const min = Math.min(toLeft, toRight, toBack, toFront);

    if (min === toLeft) x = box.minX;
    else if (min === toRight) x = box.maxX;
    else if (min === toBack) z = box.minZ;
    else z = box.maxZ;

    // Engelden itmek oyuncuyu tekrar duvara sokabilir; sınırı yeniden uygula.
    x = clamp(x, bounds.minX, bounds.maxX);
    z = clamp(z, bounds.minZ, bounds.maxZ);
  }

  return { x, y: pos.y, z };
}

export function clamp(value: number, min: number, max: number): number {
  return Math.min(Math.max(value, min), max);
}
