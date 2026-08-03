'use client';

import { useMemo } from 'react';
import * as THREE from 'three';
import { BENCHES, PALETTE, ROOM } from '@/lib/museum';

/**
 * Salon kabuğu ve banklar. Tüm geometri prosedürel [SABİT].
 * Geometri ve materyaller paylaşılıyor — bank başına yeni buffer üretilmiyor.
 */
export default function Gallery() {
  const wallMat = useMemo(
    () => new THREE.MeshStandardMaterial({ color: PALETTE.wall, roughness: 0.95 }),
    [],
  );
  const floorMat = useMemo(
    () =>
      new THREE.MeshStandardMaterial({
        color: PALETTE.floor,
        roughness: 0.75,
        metalness: 0,
      }),
    [],
  );
  const ceilingMat = useMemo(
    () => new THREE.MeshStandardMaterial({ color: PALETTE.ceiling, roughness: 1 }),
    [],
  );
  const woodMat = useMemo(
    () => new THREE.MeshStandardMaterial({ color: '#6f5a44', roughness: 0.6 }),
    [],
  );
  const legMat = useMemo(
    () =>
      new THREE.MeshStandardMaterial({ color: '#2b2723', roughness: 0.5, metalness: 0.3 }),
    [],
  );

  const benchSeat = useMemo(() => new THREE.BoxGeometry(1.8, 0.09, 0.5), []);
  const benchLeg = useMemo(() => new THREE.BoxGeometry(0.07, 0.42, 0.42), []);

  const { width, length, height } = ROOM;
  const halfW = width / 2;
  const halfL = length / 2;

  return (
    <group>
      {/* Zemin */}
      <mesh
        rotation={[-Math.PI / 2, 0, 0]}
        position={[0, 0, 0]}
        receiveShadow
        material={floorMat}
      >
        <planeGeometry args={[width, length]} />
      </mesh>

      {/* Tavan */}
      <mesh rotation={[Math.PI / 2, 0, 0]} position={[0, height, 0]} material={ceilingMat}>
        <planeGeometry args={[width, length]} />
      </mesh>

      {/* Sol duvar (+x'e bakar) */}
      <mesh
        rotation={[0, Math.PI / 2, 0]}
        position={[-halfW, height / 2, 0]}
        receiveShadow
        material={wallMat}
      >
        <planeGeometry args={[length, height]} />
      </mesh>

      {/* Sağ duvar (-x'e bakar) */}
      <mesh
        rotation={[0, -Math.PI / 2, 0]}
        position={[halfW, height / 2, 0]}
        receiveShadow
        material={wallMat}
      >
        <planeGeometry args={[length, height]} />
      </mesh>

      {/* Dip duvar (odak noktası) */}
      <mesh position={[0, height / 2, -halfL]} receiveShadow material={wallMat}>
        <planeGeometry args={[width, height]} />
      </mesh>

      {/* Giriş duvarı — arkadan bakınca boşluk görünmesin */}
      <mesh rotation={[0, Math.PI, 0]} position={[0, height / 2, halfL]} material={wallMat}>
        <planeGeometry args={[width, height]} />
      </mesh>

      {/* Zemin süpürgeliği — sıcak ışığı toplayan ince şerit */}
      {[-halfW + 0.02, halfW - 0.02].map((x, i) => (
        <mesh
          key={i}
          position={[x, 0.06, 0]}
          rotation={[0, i === 0 ? Math.PI / 2 : -Math.PI / 2, 0]}
          material={legMat}
        >
          <planeGeometry args={[length, 0.12]} />
        </mesh>
      ))}

      {/* Banklar */}
      {BENCHES.map((bench, i) => (
        <group key={i} position={[bench.position[0], 0, bench.position[2]]}>
          <mesh
            geometry={benchSeat}
            material={woodMat}
            position={[0, 0.46, 0]}
            castShadow
            receiveShadow
          />
          {[-0.72, 0.72].map((x) => (
            <mesh
              key={x}
              geometry={benchLeg}
              material={legMat}
              position={[x, 0.21, 0]}
              castShadow
            />
          ))}
        </group>
      ))}
    </group>
  );
}
