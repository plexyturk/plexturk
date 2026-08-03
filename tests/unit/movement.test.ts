import { describe, it, expect } from 'vitest';
import { desiredVelocity, rightVector } from '@/lib/movement';

const FORWARD = { x: 0, z: -1 }; // -z yönüne bakıyor
const SPEED = 3.2;

describe('rightVector', () => {
  it('-z yönüne bakarken sağ taraf +x olur', () => {
    const r = rightVector(FORWARD);
    expect(r.x).toBeCloseTo(1, 6);
    expect(r.z).toBeCloseTo(0, 6);
  });

  it('+x yönüne bakarken sağ taraf +z olur', () => {
    const r = rightVector({ x: 1, z: 0 });
    expect(r.x).toBeCloseTo(0, 6);
    expect(r.z).toBeCloseTo(1, 6);
  });
});

describe('desiredVelocity', () => {
  it('W ileri götürür (-z)', () => {
    const v = desiredVelocity(FORWARD, 0, 1, SPEED);
    expect(v.z).toBeCloseTo(-SPEED, 5);
    expect(v.x).toBeCloseTo(0, 5);
  });

  it('S geri götürür (+z)', () => {
    expect(desiredVelocity(FORWARD, 0, -1, SPEED).z).toBeCloseTo(SPEED, 5);
  });

  it('D sağa götürür (+x) — A/D ters olmamalı', () => {
    expect(desiredVelocity(FORWARD, 1, 0, SPEED).x).toBeCloseTo(SPEED, 5);
  });

  it('A sola götürür (-x)', () => {
    expect(desiredVelocity(FORWARD, -1, 0, SPEED).x).toBeCloseTo(-SPEED, 5);
  });

  it('çapraz hareket hızı artırmaz', () => {
    const v = desiredVelocity(FORWARD, 1, 1, SPEED);
    expect(Math.hypot(v.x, v.z)).toBeCloseTo(SPEED, 5);
  });

  it('girdi yokken hız sıfır', () => {
    const v = desiredVelocity(FORWARD, 0, 0, SPEED);
    expect(Math.hypot(v.x, v.z)).toBeCloseTo(0, 6);
  });
});
