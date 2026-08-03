import { describe, it, expect } from 'vitest';
import {
  dirFromDegrees,
  isArtworkFocusable,
  selectActiveArtwork,
} from '@/lib/focus';
import type { Vec3 } from '@/lib/types';

const PLAYER: Vec3 = { x: 0, y: 1.65, z: 0 };
const FORWARD = dirFromDegrees(0); // -z yönü

/** Oyuncudan `deg` derece sapmayla `d` metre uzağa eser koyar. */
function artAt(d: number, deg: number): Vec3 {
  const rad = (deg * Math.PI) / 180;
  return { x: d * Math.sin(rad), y: 1.5, z: -d * Math.cos(rad) };
}

describe('isArtworkFocusable — mesafe kapısı', () => {
  it('2.9m ve tam karşıda: odaklanabilir', () => {
    expect(isArtworkFocusable(PLAYER, FORWARD, artAt(2.9, 0))).toBe(true);
  });

  it('3.1m ve tam karşıda: odaklanamaz', () => {
    expect(isArtworkFocusable(PLAYER, FORWARD, artAt(3.1, 0))).toBe(false);
  });

  it('tam eşikte (3.0m) odaklanabilir', () => {
    expect(isArtworkFocusable(PLAYER, FORWARD, artAt(3.0, 0))).toBe(true);
  });
});

describe('isArtworkFocusable — açı kapısı (dot ≥ 0.75, ≈41° koni)', () => {
  it('1m/30°: koninin içinde, odaklanabilir', () => {
    expect(isArtworkFocusable(PLAYER, FORWARD, artAt(1, 30))).toBe(true);
  });

  it('1m/60°: koninin dışında, odaklanamaz', () => {
    // Şartnamedeki "1m/60° → true" vektörü eşikle çelişiyordu; bkz. DECISIONS.md
    expect(isArtworkFocusable(PLAYER, FORWARD, artAt(1, 60))).toBe(false);
  });

  it('1m/90° (yandan): odaklanamaz', () => {
    expect(isArtworkFocusable(PLAYER, FORWARD, artAt(1, 90))).toBe(false);
  });

  it('1m/180° (sırt dönük): odaklanamaz', () => {
    expect(isArtworkFocusable(PLAYER, FORWARD, artAt(1, 180))).toBe(false);
  });

  it('kamera tam yukarı bakıyorsa yatay yön yok: odaklanamaz', () => {
    expect(isArtworkFocusable(PLAYER, { x: 0, y: 1, z: 0 }, artAt(1, 0))).toBe(false);
  });
});

describe('selectActiveArtwork', () => {
  const candidates = [
    { id: 'far', position: artAt(2.8, 10) },
    { id: 'near', position: artAt(1.4, 10) },
    { id: 'behind', position: artAt(1.0, 180) },
    { id: 'outOfRange', position: artAt(9, 0) },
  ];

  it('uygun olanlar arasında en yakını seçer', () => {
    expect(selectActiveArtwork(PLAYER, FORWARD, candidates)).toBe('near');
  });

  it('hiçbiri uygun değilse null döner', () => {
    const onlyBad = candidates.filter((c) => c.id === 'behind' || c.id === 'outOfRange');
    expect(selectActiveArtwork(PLAYER, FORWARD, onlyBad)).toBeNull();
  });

  it('boş listede null döner', () => {
    expect(selectActiveArtwork(PLAYER, FORWARD, [])).toBeNull();
  });
});
