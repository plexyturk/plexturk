'use client';

import { AnimatePresence, motion } from 'framer-motion';
import { useEffect } from 'react';
import { PROJECTS, CONTACT } from '@/data/projects';
import { CONTACT_PANEL, useMuseum } from '@/store/useMuseum';

const EASE = [0.22, 1, 0.36, 1] as const;
const DURATION = 0.32;

/**
 * Hem 3B müzenin hem 2B mobil galerinin kullandığı panel.
 * Three.js'e hiçbir bağımlılığı yok [SABİT] — mobil yolunda da yüklenebilmeli.
 */
export default function ProjectPanel() {
  const openPanel = useMuseum((s) => s.openPanel);
  const closePanel = useMuseum((s) => s.closePanel);

  // Escape yalnızca paneli kapatır. Pointer lock zaten panel açılırken bırakıldı.
  useEffect(() => {
    if (!openPanel) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') closePanel();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [openPanel, closePanel]);

  const project = PROJECTS.find((p) => p.id === openPanel) ?? null;
  const isContact = openPanel === CONTACT_PANEL;

  return (
    <AnimatePresence>
      {openPanel && (
        <motion.div
          key="panel-root"
          className="fixed inset-0 z-50 flex items-end justify-center sm:items-center"
          initial={{ opacity: 0 }}
          animate={{ opacity: 1 }}
          exit={{ opacity: 0 }}
          transition={{ duration: DURATION, ease: EASE }}
          data-testid="project-panel"
        >
          <div
            className="absolute inset-0 bg-black/55"
            onClick={closePanel}
            aria-hidden
          />

          <motion.div
            role="dialog"
            aria-modal="true"
            aria-label={project ? project.title : CONTACT.name}
            className="panel-surface relative m-4 w-full max-w-2xl rounded-2xl p-7 sm:p-10"
            initial={{ opacity: 0, y: 24 }}
            animate={{ opacity: 1, y: 0 }}
            exit={{ opacity: 0, y: 16 }}
            transition={{ duration: DURATION, ease: EASE }}
          >
            <button
              onClick={closePanel}
              aria-label="Paneli kapat"
              data-testid="panel-close"
              className="absolute right-5 top-5 rounded-full border border-white/15 px-3 py-1 text-xs tracking-wide text-bone/70 transition hover:border-warm/50 hover:text-warm"
            >
              ESC ✕
            </button>

            {project ? <ProjectBody project={project} /> : isContact ? <ContactBody /> : null}
          </motion.div>
        </motion.div>
      )}
    </AnimatePresence>
  );
}

function ProjectBody({ project }: { project: (typeof PROJECTS)[number] }) {
  return (
    <>
      <p className="text-[11px] uppercase tracking-[0.22em] text-warm/80">
        {project.category}
      </p>
      <h2 className="mt-3 text-3xl leading-tight sm:text-4xl">{project.title}</h2>

      <p className="mt-5 max-w-prose text-[15px] leading-relaxed text-bone/75">
        {project.description}
      </p>

      <dl className="mt-7 grid grid-cols-2 gap-5 border-t border-white/10 pt-6 text-sm sm:grid-cols-3">
        <div>
          <dt className="text-[11px] uppercase tracking-[0.18em] text-bone/45">Rol</dt>
          <dd className="mt-1.5 text-bone/90">{project.role}</dd>
        </div>
        <div>
          <dt className="text-[11px] uppercase tracking-[0.18em] text-bone/45">Yıl</dt>
          <dd className="mt-1.5 text-bone/90">{project.year}</dd>
        </div>
        <div className="col-span-2 sm:col-span-1">
          <dt className="text-[11px] uppercase tracking-[0.18em] text-bone/45">
            Teknoloji
          </dt>
          <dd className="mt-1.5 flex flex-wrap gap-1.5">
            {project.tech.map((t) => (
              <span
                key={t}
                className="rounded-full border border-white/12 px-2.5 py-0.5 text-xs text-bone/80"
              >
                {t}
              </span>
            ))}
          </dd>
        </div>
      </dl>

      <a
        href="#"
        onClick={(e) => e.preventDefault()}
        className="mt-8 inline-flex items-center gap-2 rounded-full bg-warm px-6 py-2.5 text-sm font-medium text-ink transition hover:bg-warm/85"
      >
        Projeyi Gör
        <span aria-hidden>→</span>
      </a>
    </>
  );
}

function ContactBody() {
  return (
    <>
      <p className="text-[11px] uppercase tracking-[0.22em] text-warm/80">
        Koleksiyonun sonu
      </p>
      <h2 className="mt-3 text-3xl leading-tight sm:text-4xl">{CONTACT.name}</h2>

      <p className="mt-4 text-[15px] leading-relaxed text-bone/75">
        {CONTACT.roles.join(' · ')}
      </p>

      <div className="mt-7 border-t border-white/10 pt-6">
        <p className="text-[11px] uppercase tracking-[0.18em] text-bone/45">
          Çalıştığı teknolojiler
        </p>
        <div className="mt-3 flex flex-wrap gap-1.5">
          {CONTACT.skills.map((s) => (
            <span
              key={s}
              className="rounded-full border border-white/12 px-2.5 py-0.5 text-xs text-bone/80"
            >
              {s}
            </span>
          ))}
        </div>
      </div>

      <div className="mt-7 flex flex-wrap gap-2.5">
        {CONTACT.links.map((l) => (
          <a
            key={l.label}
            href={l.href}
            onClick={(e) => e.preventDefault()}
            className="rounded-full border border-white/15 px-5 py-2 text-sm text-bone/85 transition hover:border-warm/60 hover:text-warm"
          >
            {l.label}
          </a>
        ))}
      </div>

      <p className="mt-6 text-xs text-bone/40">
        Bağlantılar bu tanıtım sürümünde yer tutucudur.
      </p>
    </>
  );
}
