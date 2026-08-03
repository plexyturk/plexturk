'use client';

import { motion } from 'framer-motion';
import { useEffect, useRef } from 'react';
import { createArtCanvas } from '@/lib/artTexture';
import { CONTACT, PROJECTS } from '@/data/projects';
import { TOTAL_PROJECTS, useMuseum } from '@/store/useMuseum';
import type { Project } from '@/lib/types';

const EASE = [0.22, 1, 0.36, 1] as const;

/**
 * Mobil / WebGL'siz yol. Masaüstü deneyiminin küçültülmüş hâli değil —
 * aynı altı proje, aynı tipografi ve sıcak ışık kimliği, 2B galeri olarak.
 * Kartlar aynı ProjectPanel'i açar.
 */
export default function MobileGallery({
  reason,
  onForce3D,
}: {
  reason: 'mobile' | 'webgl';
  onForce3D?: () => void;
}) {
  const visited = useMuseum((s) => s.visited);
  const openProject = useMuseum((s) => s.openProject);
  const openContact = useMuseum((s) => s.openContact);
  const allExplored = visited.length >= TOTAL_PROJECTS;

  return (
    <main className="warm-wash min-h-dvh px-5 pb-24 pt-14 sm:px-8" data-testid="mobile-gallery">
      <header className="mx-auto max-w-3xl">
        <p className="text-[10px] uppercase tracking-[0.3em] text-warm/70">
          The Interactive Project Museum
        </p>
        <h1 className="mt-4 font-display text-4xl leading-tight text-bone/95">
          {CONTACT.name}
        </h1>
        <p className="mt-3 text-sm leading-relaxed text-bone/60">
          {CONTACT.roles.join(' · ')}
        </p>

        <div className="mt-7 rounded-xl border border-white/10 bg-black/25 px-4 py-3 text-[13px] leading-relaxed text-bone/65">
          {reason === 'webgl' ? (
            <>
              Cihazınızda 3B görüntüleme başlatılamadı. Koleksiyonu buradan
              gezebilirsiniz.
            </>
          ) : (
            <>Gezilebilir 3B müze masaüstü tarayıcıda açılır. Koleksiyon burada da tam.</>
          )}
          {onForce3D && (
            <button
              onClick={onForce3D}
              className="mt-2 block text-warm/85 underline underline-offset-4"
            >
              Yine de 3B müzeyi aç
            </button>
          )}
        </div>

        <p className="mt-6 text-[11px] uppercase tracking-[0.2em] text-bone/40">
          İncelenen projeler {visited.length} / {TOTAL_PROJECTS}
        </p>
      </header>

      <div className="mx-auto mt-9 grid max-w-3xl gap-4 sm:grid-cols-2">
        {PROJECTS.map((project, i) => (
          <motion.button
            key={project.id}
            onClick={() => openProject(project.id)}
            data-testid="mobile-card"
            initial={{ opacity: 0, y: 18 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ duration: 0.4, delay: i * 0.05, ease: EASE }}
            className="group overflow-hidden rounded-2xl border border-white/10 bg-black/25 text-left transition hover:border-warm/40"
          >
            <ArtThumb project={project} />
            <div className="p-4">
              <p className="text-[10px] uppercase tracking-[0.2em] text-warm/75">
                {project.category}
              </p>
              <h2 className="mt-2 font-display text-lg leading-snug text-bone/92">
                {project.title}
              </h2>
              <p className="mt-2 text-xs text-bone/45">{project.tech.join(' · ')}</p>
              {visited.includes(project.id) && (
                <p className="mt-3 text-[10px] uppercase tracking-[0.18em] text-warm/60">
                  İncelendi
                </p>
              )}
            </div>
          </motion.button>
        ))}
      </div>

      <div className="mx-auto mt-10 max-w-3xl">
        <button
          onClick={openContact}
          disabled={!allExplored}
          data-testid="mobile-contact"
          className="w-full rounded-2xl border border-white/12 px-6 py-6 text-center transition disabled:opacity-40 enabled:hover:border-warm/50"
        >
          <p className="font-display text-xl text-bone/90">
            {allExplored ? 'Koleksiyonun tamamını gezdiniz.' : 'İletişim enstalasyonu'}
          </p>
          <p className="mt-2 text-xs text-bone/50">
            {allExplored
              ? 'İletişim panelini açmak için dokunun'
              : `Altı projenin tamamı incelenince açılır (${visited.length}/${TOTAL_PROJECTS})`}
          </p>
        </button>
      </div>
    </main>
  );
}

/** Kart görseli — 3B'dekiyle aynı prosedürel kompozisyon, canvas olarak. */
function ArtThumb({ project }: { project: Project }) {
  const hostRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const host = hostRef.current;
    if (!host || host.firstChild) return;
    const canvas = createArtCanvas(project.variant, project.accent);
    canvas.style.width = '100%';
    canvas.style.height = '100%';
    canvas.style.display = 'block';
    host.appendChild(canvas);
  }, [project.variant, project.accent]);

  return <div ref={hostRef} className="aspect-[16/10] w-full overflow-hidden bg-ink" />;
}
