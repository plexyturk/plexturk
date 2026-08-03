'use client';

import { create } from 'zustand';
import { PROJECTS } from '@/data/projects';

export const CONTACT_PANEL = 'contact';

type MuseumState = {
  /** Odaklanan eserin id'si — her karede güncellenebilir, aynı değerde set edilmez. */
  activeId: string | null;
  /** Açık panel: proje id'si, 'contact' veya null. */
  openPanel: string | null;
  /** İncelenmiş proje id'leri (sırayla, tekrarsız). */
  visited: string[];
  pointerLocked: boolean;
  hasMoved: boolean;

  setActiveId: (id: string | null) => void;
  setPointerLocked: (locked: boolean) => void;
  markMoved: () => void;
  openProject: (id: string) => void;
  openContact: () => void;
  closePanel: () => void;
};

export const useMuseum = create<MuseumState>((set, get) => ({
  activeId: null,
  openPanel: null,
  visited: [],
  pointerLocked: false,
  hasMoved: false,

  // useFrame içinden her karede çağrılıyor; değer değişmediyse abonelere dokunma.
  setActiveId: (id) => {
    if (get().activeId === id) return;
    set({ activeId: id });
  },

  setPointerLocked: (locked) => {
    if (get().pointerLocked === locked) return;
    set({ pointerLocked: locked });
  },

  markMoved: () => {
    if (get().hasMoved) return;
    set({ hasMoved: true });
  },

  openProject: (id) => {
    const { visited } = get();
    set({
      openPanel: id,
      // Aynı proje ikinci kez sayılmaz.
      visited: visited.includes(id) ? visited : [...visited, id],
    });
  },

  openContact: () => set({ openPanel: CONTACT_PANEL }),

  closePanel: () => set({ openPanel: null }),
}));

export const TOTAL_PROJECTS = PROJECTS.length;

export function selectAllExplored(state: MuseumState): boolean {
  return state.visited.length >= TOTAL_PROJECTS;
}
