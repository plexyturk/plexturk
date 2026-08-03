'use client';

import { AnimatePresence, motion } from 'framer-motion';
import { PROJECTS } from '@/data/projects';
import { CONTACT_PANEL, TOTAL_PROJECTS, useMuseum } from '@/store/useMuseum';

const EASE = [0.22, 1, 0.36, 1] as const;

export default function Hud() {
  const activeId = useMuseum((s) => s.activeId);
  const visited = useMuseum((s) => s.visited);
  const openPanel = useMuseum((s) => s.openPanel);
  const pointerLocked = useMuseum((s) => s.pointerLocked);
  const hasMoved = useMuseum((s) => s.hasMoved);

  const explored = visited.length;
  const allExplored = explored >= TOTAL_PROJECTS;
  const panelOpen = openPanel !== null;

  // Odaktaki hedef bir proje ya da finale enstalasyonu olabilir.
  const activeProject = PROJECTS.find((p) => p.id === activeId) ?? null;
  const activeLabel = activeProject
    ? activeProject.title
    : activeId === CONTACT_PANEL
      ? 'İletişim enstalasyonu'
      : null;

  return (
    <div className="pointer-events-none fixed inset-0 z-40 select-none">
      {/* İlerleme */}
      <AnimatePresence>
        {!panelOpen && (
          <motion.div
            key="progress"
            initial={{ opacity: 0, y: -8 }}
            animate={{ opacity: 1, y: 0 }}
            exit={{ opacity: 0, y: -8 }}
            transition={{ duration: 0.3, ease: EASE }}
            className="absolute right-6 top-6 text-right"
            data-testid="progress"
          >
            <p className="text-[10px] uppercase tracking-[0.24em] text-bone/45">
              İncelenen projeler
            </p>
            <p className="mt-1 font-display text-2xl text-bone/90">
              {explored} <span className="text-bone/35">/ {TOTAL_PROJECTS}</span>
            </p>
            {allExplored && (
              <p className="mt-1 text-[11px] tracking-wide text-warm/85">
                Koleksiyonun tamamını gezdiniz.
              </p>
            )}
          </motion.div>
        )}
      </AnimatePresence>

      {/* Nişangâh */}
      {pointerLocked && !panelOpen && (
        <div className="absolute left-1/2 top-1/2 h-1 w-1 -translate-x-1/2 -translate-y-1/2 rounded-full bg-bone/45" />
      )}

      {/* Başlangıç talimatları — hareket başlayınca söner */}
      <AnimatePresence>
        {!hasMoved && !panelOpen && (
          <motion.div
            key="instructions"
            // x:'-50%' animasyonda taşınmalı: framer-motion inline transform yazıyor
            // ve Tailwind'in -translate-x-1/2 sınıfını eziyordu.
            initial={{ opacity: 0, y: 12, x: '-50%' }}
            animate={{ opacity: 1, y: 0, x: '-50%' }}
            exit={{ opacity: 0, y: 8, x: '-50%' }}
            transition={{ duration: 0.45, ease: EASE }}
            className="absolute bottom-16 left-1/2 text-center"
            data-testid="instructions"
          >
            <div className="flex items-center gap-6 rounded-full border border-white/10 bg-black/35 px-7 py-3 text-sm text-bone/75 backdrop-blur">
              <span>
                <Key>W</Key>
                <Key>A</Key>
                <Key>S</Key>
                <Key>D</Key> hareket
              </span>
              <span className="text-bone/20">|</span>
              <span>Fare ile bakış</span>
              <span className="text-bone/20">|</span>
              <span>
                <Key>E</Key> incele
              </span>
            </div>
          </motion.div>
        )}
      </AnimatePresence>

      {/* Odaklanan esere ait çağrı */}
      <AnimatePresence>
        {activeLabel && pointerLocked && !panelOpen && (
          <motion.div
            key={activeId}
            initial={{ opacity: 0, y: 10, x: '-50%' }}
            animate={{ opacity: 1, y: 0, x: '-50%' }}
            exit={{ opacity: 0, y: 6, x: '-50%' }}
            transition={{ duration: 0.2, ease: EASE }}
            className="absolute bottom-32 left-1/2 text-center"
            data-testid="inspect-prompt"
          >
            <p className="font-display text-lg text-bone/90">{activeLabel}</p>
            <p className="mt-2 text-xs tracking-[0.2em] text-warm/85">
              <Key>E</Key> İLE İNCELE
            </p>
          </motion.div>
        )}
      </AnimatePresence>

      {/* Lock kaybında dönüş ipucu — Escape her koşulda lock'u bırakır (bkz. CONSTRAINTS) */}
      <AnimatePresence>
        {!pointerLocked && !panelOpen && hasMoved && (
          <motion.div
            key="resume"
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            exit={{ opacity: 0 }}
            transition={{ duration: 0.3, ease: EASE }}
            className="absolute inset-0 flex items-center justify-center bg-black/45"
            data-testid="resume-hint"
          >
            <p className="text-sm tracking-[0.18em] text-bone/80">
              DEVAM ETMEK İÇİN TIKLAYIN
            </p>
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  );
}

function Key({ children }: { children: React.ReactNode }) {
  return (
    <kbd className="mx-0.5 inline-flex h-5 min-w-5 items-center justify-center rounded border border-white/20 px-1 font-body text-[11px] text-bone/85">
      {children}
    </kbd>
  );
}
