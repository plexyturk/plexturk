export type Vec3 = { x: number; y: number; z: number };

/** Yatay düzlemde eksen hizalı sınır. y ile ilgilenmiyoruz: zıplama yok. */
export type Bounds = {
  minX: number;
  maxX: number;
  minZ: number;
  maxZ: number;
};

export type AABB = Bounds;

export type FocusCandidate = {
  id: string;
  /** Eserin dünya koordinatındaki merkezi. */
  position: Vec3;
};

export type Project = {
  id: string;
  title: string;
  category: string;
  tech: string[];
  role: string;
  year: string;
  description: string;
  /** Prosedürel çerçeve görselinin varyantı (0-5). */
  variant: number;
  accent: string;
};
