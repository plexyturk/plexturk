import { describe, it, expect } from 'vitest';
import { buildCandidates, CONTACT_TARGET_ID, WALL_X } from '@/lib/museum';
import { PROJECTS } from '@/data/projects';

describe('buildCandidates — finale kapısı', () => {
  it('6/6 tamamlanmadan finale hedefi listede YOK', () => {
    const ids = buildCandidates(false).map((c) => c.id);
    expect(ids).not.toContain(CONTACT_TARGET_ID);
    expect(ids).toHaveLength(6);
  });

  it('6/6 tamamlanınca finale hedefi listeye giriyor', () => {
    const ids = buildCandidates(true).map((c) => c.id);
    expect(ids).toContain(CONTACT_TARGET_ID);
    expect(ids).toHaveLength(7);
  });

  it('altı proje iki duvara üçer üçer dağılmış', () => {
    const list = buildCandidates(false);
    expect(list.slice(0, 3).every((c) => c.position.x === -WALL_X)).toBe(true);
    expect(list.slice(3, 6).every((c) => c.position.x === WALL_X)).toBe(true);
  });

  it('hedef id’leri proje id’leriyle birebir eşleşiyor', () => {
    expect(buildCandidates(false).map((c) => c.id)).toEqual(PROJECTS.map((p) => p.id));
  });
});
