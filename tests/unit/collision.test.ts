import { describe, it, expect } from 'vitest';
import { clampToRoom } from '@/lib/collision';
import type { AABB, Bounds } from '@/lib/types';

const BOUNDS: Bounds = { minX: -3.6, maxX: 3.6, minZ: -14.5, maxZ: 14.5 };
const BENCH: AABB = { minX: -1.15, maxX: 1.15, minZ: -0.5, maxZ: 0.5 };

const at = (x: number, z: number) => ({ x, y: 1.65, z });

describe('clampToRoom — oda sınırları', () => {
  it('salonun içindeki konumu değiştirmez', () => {
    expect(clampToRoom(at(1.2, 6), BOUNDS)).toEqual(at(1.2, 6));
  });

  it('sağ duvarın ötesini sınıra çeker', () => {
    expect(clampToRoom(at(9.9, 6), BOUNDS).x).toBe(3.6);
  });

  it('sol duvarın ötesini sınıra çeker', () => {
    expect(clampToRoom(at(-9.9, 6), BOUNDS).x).toBe(-3.6);
  });

  it('dip duvarın ötesini sınıra çeker', () => {
    expect(clampToRoom(at(0, -80), BOUNDS).z).toBe(-14.5);
  });

  it('giriş duvarının ötesini sınıra çeker', () => {
    expect(clampToRoom(at(0, 80), BOUNDS).z).toBe(14.5);
  });

  it('tam sınırdaki konumu olduğu gibi bırakır', () => {
    expect(clampToRoom(at(3.6, 14.5), BOUNDS)).toEqual(at(3.6, 14.5));
  });

  it('y bileşenine dokunmaz (zıplama yok)', () => {
    expect(clampToRoom(at(99, 99), BOUNDS).y).toBe(1.65);
  });
});

describe('clampToRoom — bank engelleri', () => {
  it('bankın içindeki oyuncuyu en yakın kenardan dışarı iter', () => {
    // x=1.0, bankın sağ kenarına (1.15) 0.15; diğer kenarlar daha uzak.
    const out = clampToRoom(at(1.0, 0.1), BOUNDS, [BENCH]);
    expect(out.x).toBe(1.15);
    expect(out.z).toBe(0.1);
  });

  it('bankın önündeki oyuncuyu z ekseninde dışarı iter', () => {
    // z=0.45, ön kenara (0.5) 0.05 — en kısa kaçış bu.
    const out = clampToRoom(at(0, 0.45), BOUNDS, [BENCH]);
    expect(out.z).toBe(0.5);
    expect(out.x).toBe(0);
  });

  it('bankın dışındaki oyuncuya dokunmaz', () => {
    expect(clampToRoom(at(2.5, 0), BOUNDS, [BENCH])).toEqual(at(2.5, 0));
  });

  it('engelden itilen oyuncu yine de oda sınırları içinde kalır', () => {
    const wideBench: AABB = { minX: -10, maxX: 3.4, minZ: -1, maxZ: 1 };
    const out = clampToRoom(at(3.0, 0), BOUNDS, [wideBench]);
    expect(out.x).toBeLessThanOrEqual(3.6);
    expect(out.x).toBeGreaterThanOrEqual(-3.6);
  });
});
