import type { FlatSighting, Gull, Species, Status } from './types';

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

/** Flatten all gulls' sightings, tagging each with its ring + species. */
export function flattenSightings(gulls: Gull[]): FlatSighting[] {
  return gulls.flatMap((g) =>
    g.sightings.map((s) => ({ ...s, ring: g.ring, species: g.species })),
  );
}

/** Build a CSV string from flat sightings and trigger a download. */
export function downloadCsv(rows: FlatSighting[], filename = 'flat-holm-gulls.csv'): void {
  const head = [
    'Ring',
    'Species',
    'Date',
    'Time',
    'Location',
    'Latitude',
    'Longitude',
    'Observer',
    'Email',
    'Status',
    'Notes',
  ];
  const esc = (c: unknown) => `"${String(c ?? '').replace(/"/g, '""')}"`;
  const lines = [head.map(esc).join(',')];
  for (const s of rows) {
    lines.push(
      [
        s.ring,
        s.species,
        fmtDate(s.date),
        s.time,
        s.location,
        s.lat,
        s.lon,
        s.observer,
        s.email,
        s.status,
        (s.note || '').replace(/\n/g, ' '),
      ]
        .map(esc)
        .join(','),
    );
  }
  const blob = new Blob([lines.join('\n')], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 500);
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
