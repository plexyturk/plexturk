import { PROJECTS } from '@/data/projects';
import type { AABB, Bounds, FocusCandidate } from './types';

/** Salon ölçüleri [BAŞLANGIÇ] — 8m × 30m × 4.5m. */
export const ROOM = {
  width: 8,
  length: 30,
  height: 4.5,
} as const;

/** Oyuncunun kalabileceği alan. Duvarlardan 0.4m pay bırakılmış. */
export const BOUNDS: Bounds = {
  minX: -3.6,
  maxX: 3.6,
  minZ: -14.5,
  maxZ: 14.5,
};

export const EYE_HEIGHT = 1.65;
export const WALK_SPEED = 3.2;

/** Eser merkezleri: her duvarda 3 adet, 4m aralıkla. */
export const ARTWORK_Z = [4, 0, -4] as const;
export const WALL_X = 3.95;
export const ARTWORK_Y = 1.5;

/** Bank konumları — engel olarak da kullanılıyor. */
export const BENCHES = [
  { position: [0, 0, 7.5] as const, rotation: 0 },
  { position: [0, 0, 0] as const, rotation: 0 },
  { position: [0, 0, -7.5] as const, rotation: 0 },
];

/** Bankların yatay çarpışma kutuları (bank 1.8m × 0.5m + 0.25m oyuncu payı). */
export const OBSTACLES: AABB[] = BENCHES.map((b) => ({
  minX: b.position[0] - 1.15,
  maxX: b.position[0] + 1.15,
  minZ: b.position[2] - 0.5,
  maxZ: b.position[2] + 0.5,
}));

/** Finale duvarı salonun dip noktasında. */
export const FINALE_Z = -14.85;

export const SPAWN = { x: 0, y: EYE_HEIGHT, z: 13 };

export const PALETTE = {
  floor: '#8a6f52',
  wall: '#f2ede4',
  ceiling: '#241f1a',
  frame: '#2b2723',
  warm: '#ffd9a0',
} as const;

export const CONTACT_TARGET_ID = 'contact';

/**
 * Odaklanabilir hedefler. Finale enstalasyonu listeye YALNIZCA altı proje de
 * incelendikten sonra giriyor — kapı burada, bileşende değil (test edilebilsin).
 */
export function buildCandidates(allExplored: boolean): FocusCandidate[] {
  const list: FocusCandidate[] = PROJECTS.map((p, i) => {
    const onLeft = i < 3;
    return {
      id: p.id,
      position: { x: onLeft ? -WALL_X : WALL_X, y: ARTWORK_Y, z: ARTWORK_Z[i % 3] },
    };
  });
  if (allExplored) {
    list.push({ id: CONTACT_TARGET_ID, position: { x: 0, y: ARTWORK_Y, z: -14.5 } });
  }
  return list;
}
