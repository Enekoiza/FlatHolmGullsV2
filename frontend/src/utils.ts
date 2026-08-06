import type { Species, Status } from './types';

/** Home colony coordinates. */
export const FH = { lat: 51.3783, lon: -3.1206 };

/** Format an ISO date (yyyy-mm-dd) as dd/mm/yyyy. */
export function fmtDate(iso: string): string {
  if (!iso) return '—';
  const p = iso.split('-');
  if (p.length !== 3) return iso;
  return `${p[2]}/${p[1]}/${p[0]}`;
}

/** Great-circle distance between two points in km. */
export function haversine(lat1: number, lon1: number, lat2: number, lon2: number): number {
  const R = 6371;
  const dLat = ((lat2 - lat1) * Math.PI) / 180;
  const dLon = ((lon2 - lon1) * Math.PI) / 180;
  const a =
    Math.sin(dLat / 2) ** 2 +
    Math.cos((lat1 * Math.PI) / 180) *
      Math.cos((lat2 * Math.PI) / 180) *
      Math.sin(dLon / 2) ** 2;
  return 2 * R * Math.asin(Math.sqrt(a));
}

/** Distance of a point from the home colony in km. */
export const distFromHome = (lat: number, lon: number): number =>
  haversine(FH.lat, FH.lon, lat, lon);

/** Marker colour for a species. */
export function speciesDot(species: Species): string {
  if (species === 'Herring Gull') return '#e0982f';
  if (species === 'Great Black-backed Gull') return '#2b4b57';
  return '#2f7d8f';
}

/** Tailwind classes for a status chip. */
export function statusChipClass(status: Status): string {
  return status === 'Verified'
    ? 'bg-[#e2efe8] text-[#1c6b4a]'
    : 'bg-[#f6e6cf] text-[#9a6316]';
}

/** Today's date as yyyy-MM-dd in the browser's local timezone (not UTC — a UTC "today"
 * falls on the wrong calendar day for part of every day east of UTC). */
export const todayIso = (): string => {
  const d = new Date();
  const year = d.getFullYear();
  const month = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
};

const DECIMAL_COORDS_RE = /^(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)$/;
const DMS_COORDS_RE =
  /^(\d{1,3})°\s*(\d{1,2})'\s*(\d{1,2}(?:\.\d+)?)"?\s*([NSns])\s+(\d{1,3})°\s*(\d{1,2})'\s*(\d{1,2}(?:\.\d+)?)"?\s*([EWew])$/;

function isValidCoordinate(lat: number, lon: number): boolean {
  return Number.isFinite(lat) && Number.isFinite(lon) && lat >= -90 && lat <= 90 && lon >= -180 && lon <= 180;
}

function dmsToDecimal(degrees: number, minutes: number, seconds: number, hemisphere: string): number {
  const value = degrees + minutes / 60 + seconds / 3600;
  return hemisphere === 'S' || hemisphere === 'W' ? -value : value;
}

function toDms(value: number, positiveHemisphere: string, negativeHemisphere: string): string {
  // `-0 >= 0` is true in JS, so a value that's exactly negative zero (possible after floating
  // point subtraction near the equator/prime meridian) would otherwise show the positive
  // hemisphere for a coordinate that's meant to be negative.
  const isNegative = value < 0 || Object.is(value, -0);
  const hemisphere = isNegative ? negativeHemisphere : positiveHemisphere;
  const abs = Math.abs(value);
  let degrees = Math.floor(abs);
  let minutes = Math.floor((abs - degrees) * 60);
  let seconds = (abs - degrees - minutes / 60) * 3600;

  // Rounding to 1 decimal place can push seconds to "60.0" (e.g. 59.96 -> 60.0) — carry into
  // minutes, and minutes into degrees, so the displayed value never shows an invalid 60.
  if (Math.round(seconds * 10) >= 600) {
    seconds = 0;
    minutes += 1;
  }
  if (minutes >= 60) {
    minutes -= 60;
    degrees += 1;
  }

  return `${degrees}°${minutes}'${seconds.toFixed(1)}"${hemisphere}`;
}

/** Formats decimal coordinates as DMS, e.g. `40°38'49.0"N 8°45'26.0"W`. */
export function formatDms(lat: number, lon: number): string {
  return `${toDms(lat, 'N', 'S')} ${toDms(lon, 'E', 'W')}`;
}

/**
 * Parses coordinates typed as either decimal ("36.7509, -4.0527") or DMS
 * (`40°38'49.0"N 8°45'26.0"W`). Returns null if the text matches neither format or the
 * resulting values fall outside valid latitude/longitude ranges.
 */
export function parseCoordinates(text: string): { lat: number; lon: number } | null {
  const trimmed = text.trim();

  const decimalMatch = trimmed.match(DECIMAL_COORDS_RE);
  if (decimalMatch) {
    const lat = parseFloat(decimalMatch[1]);
    const lon = parseFloat(decimalMatch[2]);
    return isValidCoordinate(lat, lon) ? { lat, lon } : null;
  }

  const dmsMatch = trimmed.match(DMS_COORDS_RE);
  if (dmsMatch) {
    const [, latDeg, latMin, latSec, latHem, lonDeg, lonMin, lonSec, lonHem] = dmsMatch;
    // The regex only bounds these to 1-2 digits (0-99) — without this check, "10°99'99"N"
    // would silently parse as 11.65° instead of being rejected as the malformed input it is.
    if (Number(latMin) >= 60 || Number(latSec) >= 60 || Number(lonMin) >= 60 || Number(lonSec) >= 60) {
      return null;
    }
    const lat = dmsToDecimal(Number(latDeg), Number(latMin), Number(latSec), latHem.toUpperCase());
    const lon = dmsToDecimal(Number(lonDeg), Number(lonMin), Number(lonSec), lonHem.toUpperCase());
    return isValidCoordinate(lat, lon) ? { lat, lon } : null;
  }

  return null;
}

/**
 * Re-encodes an image client-side so a multi-megabyte camera photo doesn't need to travel over
 * a poor mobile connection at full size — these are illustrative sighting photos, not a
 * scientific record, so full resolution buys nothing. Uses `createImageBitmap`'s
 * `imageOrientation: 'from-image'` to apply the file's EXIF rotation during decode (a plain
 * canvas draw would otherwise ignore it and can produce a sideways image).
 *
 * Falls back to returning the original file untouched if anything goes wrong (unsupported
 * format such as HEIC in a non-Safari browser, a browser too old for this API, a decode
 * error, ...) — the caller still gets a File back either way. Also falls back if the
 * recompressed result is somehow larger than the original (small or already-compressed images).
 */
export async function compressImage(file: File, maxDimension = 1600, quality = 0.8): Promise<File> {
  try {
    const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
    try {
      const scale = Math.min(1, maxDimension / Math.max(bitmap.width, bitmap.height));
      const width = Math.round(bitmap.width * scale);
      const height = Math.round(bitmap.height * scale);

      const canvas = document.createElement('canvas');
      canvas.width = width;
      canvas.height = height;
      const ctx = canvas.getContext('2d');
      if (!ctx) return file;
      ctx.drawImage(bitmap, 0, 0, width, height);

      const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', quality));
      if (!blob || blob.size >= file.size) return file;

      const name = file.name.replace(/\.[^.]+$/, '') + '.jpg';
      return new File([blob], name, { type: 'image/jpeg' });
    } finally {
      bitmap.close();
    }
  } catch {
    return file;
  }
}

/**
 * Masks a metal ring by hiding the 3 middle digits with `*` and showing the rest,
 * giving the user most of the code without exposing it fully.
 */
export function maskMetalRing(ring: string): string {
  const digitIndexes: number[] = [];
  for (let i = 0; i < ring.length; i++) {
    if (ring[i] >= '0' && ring[i] <= '9') digitIndexes.push(i);
  }

  const start = Math.floor((digitIndexes.length - 3) / 2);
  const middle = digitIndexes.length <= 3 ? digitIndexes : digitIndexes.slice(start, start + 3);
  const hide = new Set(middle);

  return [...ring].map((ch, i) => (hide.has(i) ? '*' : ch)).join('');
}
