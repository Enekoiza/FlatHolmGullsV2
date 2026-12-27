import { fmtDate } from './utils';

export interface JourneyPoint {
  date: string;
  lat: number;
  lon: number;
}

export interface Leg<T extends JourneyPoint = JourneyPoint> {
  from: T;
  to: T;
  dateLabel: string;
  elapsed: string | null;
  moves: boolean;
}

const DAY_MS = 86_400_000;

export function byDate<T extends { date: string }>(points: T[]): T[] {
  return [...points].sort((a, b) => a.date.localeCompare(b.date));
}

export function formatElapsed(fromIso: string, toIso: string): string | null {
  const days = Math.floor((Date.parse(toIso) - Date.parse(fromIso)) / DAY_MS);
  if (Number.isNaN(days)) return null;
  if (days === 0) return 'Same day';
  return days === 1 ? '1 day later' : `${days.toLocaleString('en-GB')} days later`;
}

export function buildLegs<T extends JourneyPoint>(points: T[]): Leg<T>[] {
  const ordered = byDate(points);
  return ordered.slice(1).map((to, i) => {
    const from = ordered[i];
    return {
      from,
      to,
      dateLabel: fmtDate(to.date.slice(0, 10)),
      elapsed: formatElapsed(from.date, to.date),
      moves: from.lat !== to.lat || from.lon !== to.lon,
    };
  });
}
