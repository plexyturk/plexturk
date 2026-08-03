'use client';

import { useFrame } from '@react-three/fiber';
import { useEffect, useMemo, useRef } from 'react';
import * as THREE from 'three';
import { createArtCanvas } from '@/lib/artTexture';
import { PALETTE } from '@/lib/museum';
import { useMuseum } from '@/store/useMuseum';
import type { Project } from '@/lib/types';

const FRAME_W = 1.6;
const FRAME_H = 1.1;
const FRAME_T = 0.06;
const DEPTH = 0.08;

type Props = {
  project: Project;
  position: [number, number, number];
  /** Duvarın iç normali: sol duvar +1 (+x'e bakar), sağ duvar -1. */
  facing: 1 | -1;
  /** Işık bütçesi: yalnızca ilk üç spot gölge üretir [SABİT ≤3]. */
  castShadow: boolean;
  spotIntensity: number;
};

export default function Artwork({
  project,
  position,
  facing,
  castShadow,
  spotIntensity,
}: Props) {
  const groupRef = useRef<THREE.Group>(null);
  const frameMat = useRef<THREE.MeshStandardMaterial>(null);
  const spotRef = useRef<THREE.SpotLight>(null);

  const isActive = useMuseum((s) => s.activeId === project.id);
  const isVisited = useMuseum((s) => s.visited.includes(project.id));

  // 512×512 prosedürel doku — harici dosya yok. Bir kez üretilir.
  const texture = useMemo(() => {
    if (typeof document === 'undefined') return null;
    const tex = new THREE.CanvasTexture(createArtCanvas(project.variant, project.accent));
    tex.colorSpace = THREE.SRGBColorSpace;
    tex.anisotropy = 4;
    return tex;
  }, [project.variant, project.accent]);

  useEffect(() => () => texture?.dispose(), [texture]);

  const targetObject = useMemo(() => new THREE.Object3D(), []);
  useEffect(() => {
    targetObject.position.set(position[0], position[1], position[2]);
    if (spotRef.current) spotRef.current.target = targetObject;
  }, [targetObject, position]);

  // Odak vurgusu: emissive 0 → 0.25, spot yoğunluğu ×1.35. Yumuşak geçiş.
  useFrame((_, rawDelta) => {
    const delta = Math.min(rawDelta, 0.1);
    const k = 1 - Math.exp(-9 * delta);

    if (frameMat.current) {
      const target = isActive ? 0.25 : isVisited ? 0.05 : 0;
      frameMat.current.emissiveIntensity = THREE.MathUtils.lerp(
        frameMat.current.emissiveIntensity,
        target,
        k,
      );
    }
    if (spotRef.current) {
      const target = isActive ? spotIntensity * 1.35 : spotIntensity;
      spotRef.current.intensity = THREE.MathUtils.lerp(
        spotRef.current.intensity,
        target,
        k,
      );
    }
  });

  const rotY = facing === 1 ? Math.PI / 2 : -Math.PI / 2;

  return (
    <group>
      <group ref={groupRef} position={position} rotation={[0, rotY, 0]}>
        {/* Çerçeve gövdesi */}
        <mesh castShadow={castShadow} position={[0, 0, DEPTH / 2]}>
          <boxGeometry args={[FRAME_W, FRAME_H, DEPTH]} />
          <meshStandardMaterial
            ref={frameMat}
            color={PALETTE.frame}
            roughness={0.55}
            metalness={0.15}
            emissive={project.accent}
            emissiveIntensity={0}
          />
        </mesh>

        {/* Tuval — çerçevenin içine gömülü */}
        <mesh position={[0, 0, DEPTH + 0.001]}>
          <planeGeometry args={[FRAME_W - FRAME_T * 2, FRAME_H - FRAME_T * 2]} />
          {texture ? (
            <meshBasicMaterial map={texture} toneMapped={false} />
          ) : (
            <meshBasicMaterial color={project.accent} />
          )}
        </mesh>

        {/* Etiket */}
        <mesh position={[0, -FRAME_H / 2 - 0.16, DEPTH]}>
          <planeGeometry args={[0.34, 0.1]} />
          <meshStandardMaterial
            color="#f2ede4"
            roughness={0.9}
            emissive={isVisited ? project.accent : '#000000'}
            emissiveIntensity={isVisited ? 0.35 : 0}
          />
        </mesh>
      </group>

      <primitive object={targetObject} />
      <spotLight
        ref={spotRef}
        position={[position[0] + facing * 1.25, 3.7, position[2]]}
        color={PALETTE.warm}
        intensity={spotIntensity}
        angle={0.45}
        penumbra={0.7}
        distance={9}
        decay={2}
        castShadow={castShadow}
        shadow-mapSize={[1024, 1024]}
        shadow-bias={-0.0015}
      />
    </group>
  );
}
