import type { FocusCandidate, Vec3 } from './types';

/** Etkileşim kapısı [BAŞLANGIÇ]: mesafe ≤ 3.0m ve dot ≥ 0.75 (≈41° yarı koni). */
export const FOCUS_MAX_DISTANCE = 3.0;
export const FOCUS_MIN_DOT = 0.75;

/**
 * Mesafe ve bakış açısı yatay düzlemde (XZ) hesaplanır.
 *
 * Gerekçe: eserler zeminden 1.5m'de, kamera 1.65m'de. Dikey fark 0.15m — 3m
 * eşiğinde anlamsız. Ama oyuncu esere yakınken yere veya tavana baktığında 3B
 * dot düşer ve odak titrer. Yatay hesap hem daha kararlı hem test edilebilir.
 */
export function isArtworkFocusable(
  playerPos: Vec3,
  camDir: Vec3,
  artPos: Vec3,
  maxDistance: number = FOCUS_MAX_DISTANCE,
  minDot: number = FOCUS_MIN_DOT,
): boolean {
  const dx = artPos.x - playerPos.x;
  const dz = artPos.z - playerPos.z;
  const distance = Math.hypot(dx, dz);

  if (distance > maxDistance) return false;
  // Eserin tam içindeysek yön tanımsız; odaklanabilir say.
  if (distance < 1e-6) return true;

  const dirLen = Math.hypot(camDir.x, camDir.z);
  // Kamera tam yukarı/aşağı bakıyorsa yatay yön yok — odak yok.
  if (dirLen < 1e-6) return false;

  const dot = (dx / distance) * (camDir.x / dirLen) + (dz / distance) * (camDir.z / dirLen);
  return dot >= minDot;
}

/**
 * Aynı anda yalnızca bir eser aktif olabilir: uygun olanlar arasında en yakın kazanır.
 * Hiçbiri uygun değilse null.
 */
export function selectActiveArtwork(
  playerPos: Vec3,
  camDir: Vec3,
  candidates: FocusCandidate[],
): string | null {
  let bestId: string | null = null;
  let bestDistance = Infinity;

  for (const candidate of candidates) {
    if (!isArtworkFocusable(playerPos, camDir, candidate.position)) continue;

    const distance = Math.hypot(
      candidate.position.x - playerPos.x,
      candidate.position.z - playerPos.z,
    );
    if (distance < bestDistance) {
      bestDistance = distance;
      bestId = candidate.id;
    }
  }

  return bestId;
}

/** Derece cinsinden yatay bakış yönü — testlerde okunabilirlik için. */
export function dirFromDegrees(deg: number): Vec3 {
  const rad = (deg * Math.PI) / 180;
  return { x: Math.sin(rad), y: 0, z: -Math.cos(rad) };
}
