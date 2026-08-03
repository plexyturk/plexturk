'use client';

import { PointerLockControls } from '@react-three/drei';
import { useFrame, useThree } from '@react-three/fiber';
import { useEffect, useMemo, useRef } from 'react';
import * as THREE from 'three';
import { clampToRoom } from '@/lib/collision';
import { selectActiveArtwork } from '@/lib/focus';
import { desiredVelocity } from '@/lib/movement';
import {
  BOUNDS,
  buildCandidates,
  EYE_HEIGHT,
  OBSTACLES,
  SPAWN,
  WALK_SPEED,
} from '@/lib/museum';
import { CONTACT_PANEL, TOTAL_PROJECTS, useMuseum } from '@/store/useMuseum';

const MOVE_KEYS: Record<string, [number, number]> = {
  KeyW: [0, 1],
  ArrowUp: [0, 1],
  KeyS: [0, -1],
  ArrowDown: [0, -1],
  KeyA: [-1, 0],
  ArrowLeft: [-1, 0],
  KeyD: [1, 0],
  ArrowRight: [1, 0],
};

export default function Player() {
  const { camera, gl, scene } = useThree();
  const controls = useRef<React.ComponentRef<typeof PointerLockControls>>(null);

  const keys = useRef<Set<string>>(new Set());
  const velocity = useRef(new THREE.Vector3());
  const target = useMemo(() => new THREE.Vector3(), []);
  const worldDir = useMemo(() => new THREE.Vector3(), []);

  // Kamerayı başlangıç noktasına koy.
  useEffect(() => {
    camera.position.set(SPAWN.x, EYE_HEIGHT, SPAWN.z);
  }, [camera]);

  // Salt-okunur durum köprüsü: e2e sürücüsü kamerayı ve odağı okuyabilsin diye.
  // Yalnızca okuma yapar, hiçbir şeyi değiştirmez.
  useEffect(() => {
    const w = window as unknown as Record<string, unknown>;
    w.__museum = () => {
      const dir = new THREE.Vector3();
      camera.getWorldDirection(dir);
      const s = useMuseum.getState();
      let lights = 0;
      let shadowLights = 0;
      scene.traverse((o) => {
        const l = o as THREE.Light;
        if (l.isLight) {
          lights++;
          if (l.castShadow) shadowLights++;
        }
      });
      return {
        lights,
        shadowLights,
        x: +camera.position.x.toFixed(3),
        z: +camera.position.z.toFixed(3),
        dirX: +dir.x.toFixed(3),
        dirZ: +dir.z.toFixed(3),
        activeId: s.activeId,
        visited: s.visited.length,
        openPanel: s.openPanel,
        locked: s.pointerLocked,
      };
    };
    return () => {
      delete w.__museum;
    };
  }, [camera, scene]);

  // Klavye
  useEffect(() => {
    const down = (e: KeyboardEvent) => {
      const { openPanel, pointerLocked } = useMuseum.getState();
      if (openPanel) return; // panel açıkken hareket girdisi yok sayılır

      if (MOVE_KEYS[e.code]) {
        keys.current.add(e.code);
        if (pointerLocked) useMuseum.getState().markMoved();
        return;
      }

      if (e.code === 'KeyE' && pointerLocked) {
        inspectActive();
      }
    };

    const up = (e: KeyboardEvent) => keys.current.delete(e.code);
    const blur = () => keys.current.clear();

    window.addEventListener('keydown', down);
    window.addEventListener('keyup', up);
    window.addEventListener('blur', blur);
    return () => {
      window.removeEventListener('keydown', down);
      window.removeEventListener('keyup', up);
      window.removeEventListener('blur', blur);
    };
  }, []);

  // Tıklama: lock yokken YALNIZCA kilit başlatır (drei hallediyor), inspect etmez.
  useEffect(() => {
    const onClick = () => {
      if (!document.pointerLockElement) return;
      if (useMuseum.getState().openPanel) return;
      inspectActive();
    };
    const el = gl.domElement;
    el.addEventListener('click', onClick);
    return () => el.removeEventListener('click', onClick);
  }, [gl]);

  // Tarayıcı lock'u kendi başına bırakabilir (Escape, sekme değişimi) — state'e yansıt.
  useEffect(() => {
    const onChange = () => {
      useMuseum.getState().setPointerLocked(document.pointerLockElement !== null);
    };
    document.addEventListener('pointerlockchange', onChange);
    return () => document.removeEventListener('pointerlockchange', onChange);
  }, []);

  useFrame((_, rawDelta) => {
    const delta = Math.min(rawDelta, 0.1); // sekme dönüşündeki dev delta'yı kırp
    const { openPanel, pointerLocked } = useMuseum.getState();

    if (openPanel || !pointerLocked) {
      velocity.current.setLength(0);
      keys.current.clear();
      return;
    }

    // Girdi yönü
    let ix = 0;
    let iz = 0;
    for (const code of keys.current) {
      const dir = MOVE_KEYS[code];
      if (!dir) continue;
      ix += dir[0];
      iz += dir[1];
    }

    camera.getWorldDirection(worldDir);

    // Hız vektörü test edilen saf fonksiyondan geliyor (bkz. lib/movement.ts).
    const planar = desiredVelocity(
      { x: worldDir.x, z: worldDir.z },
      ix,
      iz,
      WALK_SPEED,
    );
    target.set(planar.x, 0, planar.z);

    // Kare bağımsız yumuşatma
    const smoothing = 1 - Math.exp(-12 * delta);
    velocity.current.lerp(target, smoothing);

    const next = {
      x: camera.position.x + velocity.current.x * delta,
      y: EYE_HEIGHT,
      z: camera.position.z + velocity.current.z * delta,
    };

    const safe = clampToRoom(next, BOUNDS, OBSTACLES);
    camera.position.set(safe.x, EYE_HEIGHT, safe.z);

    // Odak hesabı
    const allExplored = useMuseum.getState().visited.length >= TOTAL_PROJECTS;
    const activeId = selectActiveArtwork(
      { x: camera.position.x, y: camera.position.y, z: camera.position.z },
      { x: worldDir.x, y: worldDir.y, z: worldDir.z },
      buildCandidates(allExplored),
    );
    useMuseum.getState().setActiveId(activeId);
  });

  return (
    <PointerLockControls
      ref={controls}
      onLock={() => useMuseum.getState().setPointerLocked(true)}
      onUnlock={() => useMuseum.getState().setPointerLocked(false)}
    />
  );
}

/** Odaktaki hedefi açar ve pointer lock'u bırakır (panel açıkken kamera durur). */
function inspectActive() {
  const { activeId, openProject, openContact } = useMuseum.getState();
  if (!activeId) return;

  if (document.pointerLockElement) document.exitPointerLock();

  if (activeId === CONTACT_PANEL) openContact();
  else openProject(activeId);
}
