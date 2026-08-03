'use client';

import dynamic from 'next/dynamic';
import { AnimatePresence } from 'framer-motion';
import { useCallback, useEffect, useState } from 'react';
import MobileGallery from './mobile/MobileGallery';
import Hud from './ui/Hud';
import LoadingScreen from './ui/LoadingScreen';
import ProjectPanel from './ui/ProjectPanel';

/** 3B sahne yalnızca masaüstü yolunda bundle'a giriyor [SABİT]. */
const Scene = dynamic(() => import('./museum/Scene'), { ssr: false });

type Mode = 'pending' | 'three-d' | 'two-d';
type FallbackReason = 'mobile' | 'webgl';

function hasWebGL(): boolean {
  try {
    const canvas = document.createElement('canvas');
    const ctx =
      canvas.getContext('webgl2') ??
      canvas.getContext('webgl') ??
      canvas.getContext('experimental-webgl');
    return ctx !== null;
  } catch {
    return false;
  }
}

export default function ExperienceRouter() {
  // Sunucuda karar verilmiyor: ilk render nötr, tespit useEffect'te (hydration güvenliği).
  const [mode, setMode] = useState<Mode>('pending');
  const [reason, setReason] = useState<FallbackReason>('mobile');
  const [sceneReady, setSceneReady] = useState(false);
  const [forced, setForced] = useState(false);

  useEffect(() => {
    if (forced) {
      setMode(hasWebGL() ? 'three-d' : 'two-d');
      return;
    }

    // 1) Dokunmatik birincil sinyal
    const coarse =
      typeof window.matchMedia === 'function' &&
      window.matchMedia('(pointer: coarse)').matches;

    if (coarse) {
      setReason('mobile');
      setMode('two-d');
      return;
    }

    // 2) Dar pencere ikincil sinyal — "yine de aç" seçeneği kalıyor
    if (window.innerWidth < 760) {
      setReason('mobile');
      setMode('two-d');
      return;
    }

    // 3) WebGL yoksa 2B'ye düş
    if (!hasWebGL()) {
      setReason('webgl');
      setMode('two-d');
      return;
    }

    setMode('three-d');
  }, [forced]);

  // Context kaybında beyaz ekran yerine 2B galeriye düş.
  useEffect(() => {
    if (mode !== 'three-d') return;
    const onLost = (e: Event) => {
      e.preventDefault();
      setReason('webgl');
      setMode('two-d');
    };
    window.addEventListener('webglcontextlost', onLost, true);
    return () => window.removeEventListener('webglcontextlost', onLost, true);
  }, [mode]);

  const handleReady = useCallback(() => setSceneReady(true), []);
  const forceThreeD = useCallback(() => setForced(true), []);

  return (
    <>
      <AnimatePresence>
        {(mode === 'pending' || (mode === 'three-d' && !sceneReady)) && <LoadingScreen />}
      </AnimatePresence>

      {mode === 'three-d' && (
        <div className="fixed inset-0">
          <Scene onReady={handleReady} />
          <Hud />
        </div>
      )}

      {mode === 'two-d' && (
        <MobileGallery
          reason={reason}
          onForce3D={reason === 'mobile' ? forceThreeD : undefined}
        />
      )}

      {/* Panel her iki yolda da ortak */}
      <ProjectPanel />
    </>
  );
}
