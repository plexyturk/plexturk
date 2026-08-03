'use client';

import { useFrame } from '@react-three/fiber';
import { useEffect, useMemo, useRef } from 'react';
import * as THREE from 'three';
import { CONTACT } from '@/data/projects';
import { FINALE_Z, PALETTE } from '@/lib/museum';
import { TOTAL_PROJECTS, useMuseum } from '@/store/useMuseum';

/**
 * Salonun dibindeki iletişim enstalasyonu.
 * 6/6 tamamlanana kadar sönük; tamamlanınca ışık yükselir ve yazı okunur olur.
 *
 * Not: drei'nin <Text> bileşeni kullanılmadı — troika varsayılan fontu uzak
 * sunucudan çekiyor ve bu "çalışma zamanında harici ağ isteği yok" kısıtını
 * ihlal ederdi. Yazı burada da canvas'a çiziliyor.
 */
export default function FinaleWall() {
  const explored = useMuseum((s) => s.visited.length);
  const isActive = useMuseum((s) => s.activeId === 'contact');
  const allExplored = explored >= TOTAL_PROJECTS;

  const spotRef = useRef<THREE.SpotLight>(null);
  const plaqueMat = useRef<THREE.MeshStandardMaterial>(null);

  const texture = useMemo(() => {
    if (typeof document === 'undefined') return null;
    const canvas = document.createElement('canvas');
    canvas.width = 512;
    canvas.height = 256;
    const ctx = canvas.getContext('2d');
    if (!ctx) return null;

    ctx.fillStyle = '#17140f';
    ctx.fillRect(0, 0, 512, 256);

    ctx.strokeStyle = 'rgba(255,217,160,0.35)';
    ctx.lineWidth = 2;
    ctx.strokeRect(18, 18, 512 - 36, 256 - 36);

    ctx.textAlign = 'center';
    ctx.fillStyle = '#f2ede4';
    ctx.font = '600 40px Georgia, "Times New Roman", serif';
    ctx.fillText(CONTACT.name, 256, 106);

    ctx.fillStyle = 'rgba(255,217,160,0.85)';
    ctx.font = '15px system-ui, sans-serif';
    ctx.fillText('FULL-STACK  ·  CREATIVE  ·  CONTENT', 256, 142);

    ctx.fillStyle = 'rgba(242,237,228,0.5)';
    ctx.font = '13px system-ui, sans-serif';
    ctx.fillText('E ile iletişim panelini açın', 256, 190);

    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    return tex;
  }, []);

  useEffect(() => () => texture?.dispose(), [texture]);

  const targetObject = useMemo(() => {
    const o = new THREE.Object3D();
    o.position.set(0, 1.6, FINALE_Z);
    return o;
  }, []);

  useEffect(() => {
    if (spotRef.current) spotRef.current.target = targetObject;
  }, [targetObject]);

  // Kilitli 10 → açık 28 [BAŞLANGIÇ]. Yaklaşık 1.2 saniyede yükselir.
  useFrame((_, rawDelta) => {
    const delta = Math.min(rawDelta, 0.1);
    const k = 1 - Math.exp(-3.5 * delta);

    if (spotRef.current) {
      const base = allExplored ? 28 : 10;
      const target = isActive ? base * 1.25 : base;
      spotRef.current.intensity = THREE.MathUtils.lerp(
        spotRef.current.intensity,
        target,
        k,
      );
    }
    if (plaqueMat.current) {
      const target = allExplored ? (isActive ? 0.55 : 0.32) : 0.0;
      plaqueMat.current.emissiveIntensity = THREE.MathUtils.lerp(
        plaqueMat.current.emissiveIntensity,
        target,
        k,
      );
    }
  });

  return (
    <group>
      {/* Levha */}
      <mesh position={[0, 1.6, FINALE_Z + 0.06]}>
        <planeGeometry args={[3.2, 1.6]} />
        {texture ? (
          <meshStandardMaterial
            ref={plaqueMat}
            map={texture}
            roughness={0.85}
            emissiveMap={texture}
            emissive={PALETTE.warm}
            emissiveIntensity={0}
            toneMapped
          />
        ) : (
          <meshStandardMaterial ref={plaqueMat} color="#17140f" />
        )}
      </mesh>

      {/* Levhayı çerçeveleyen ince kenar */}
      <mesh position={[0, 1.6, FINALE_Z + 0.03]}>
        <planeGeometry args={[3.36, 1.76]} />
        <meshStandardMaterial color={PALETTE.frame} roughness={0.5} metalness={0.2} />
      </mesh>

      <primitive object={targetObject} />
      <spotLight
        ref={spotRef}
        position={[0, 3.9, FINALE_Z + 2.6]}
        color={PALETTE.warm}
        intensity={10}
        angle={0.5}
        penumbra={0.8}
        distance={12}
        decay={2}
      />
    </group>
  );
}
