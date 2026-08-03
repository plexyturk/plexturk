'use client';

import { Canvas } from '@react-three/fiber';
import { AdaptiveDpr, BakeShadows } from '@react-three/drei';
import { Bloom, EffectComposer } from '@react-three/postprocessing';
import * as THREE from 'three';
import { PROJECTS } from '@/data/projects';
import { ARTWORK_Y, ARTWORK_Z, EYE_HEIGHT, SPAWN, WALL_X } from '@/lib/museum';
import Artwork from './Artwork';
import FinaleWall from './FinaleWall';
import Gallery from './Gallery';
import Player from './Player';

/**
 * Işık bütçesi [SABİT]:
 *   1 ambient + 6 eser spotu + 1 finale spotu = 8  (≤ 9)
 *   gölge üreten: 3 eser spotu                     (≤ 3)
 */
const SHADOW_CASTERS = 3;
const SPOT_INTENSITY = 34; // [BAŞLANGIÇ] 18 → 34, bkz. DECISIONS.md

export default function Scene({ onReady }: { onReady?: () => void }) {
  return (
    <Canvas
      shadows
      dpr={[1, 1.75]}
      gl={{
        antialias: true,
        powerPreference: 'high-performance',
        toneMapping: THREE.ACESFilmicToneMapping,
        toneMappingExposure: 1.1,
      }}
      camera={{ fov: 58, near: 0.1, far: 60, position: [SPAWN.x, EYE_HEIGHT, SPAWN.z] }}
      onCreated={({ gl }) => {
        gl.setClearColor('#0d0b09');
        onReady?.();
      }}
    >
      <fog attach="fog" args={['#100d0b', 14, 42]} />

      <ambientLight color="#fff4e6" intensity={0.5} />

      <Gallery />

      {PROJECTS.map((project, i) => {
        const onLeft = i < 3;
        return (
          <Artwork
            key={project.id}
            project={project}
            position={[onLeft ? -WALL_X : WALL_X, ARTWORK_Y, ARTWORK_Z[i % 3]]}
            facing={onLeft ? 1 : -1}
            castShadow={i < SHADOW_CASTERS}
            spotIntensity={SPOT_INTENSITY}
          />
        );
      })}

      <FinaleWall />
      <Player />

      {/* Yalnızca bloom [SABİT] — başka efekt yok. */}
      <EffectComposer>
        <Bloom intensity={0.35} luminanceThreshold={0.9} luminanceSmoothing={0.3} mipmapBlur />
      </EffectComposer>

      <AdaptiveDpr pixelated={false} />
      <BakeShadows />
    </Canvas>
  );
}
