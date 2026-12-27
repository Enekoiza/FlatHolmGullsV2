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

/** The API sends a legacy MySQL "0000-00-00" date as year 0001. */
const isMissing = (iso: string) => !iso || iso.startsWith('0001-');
const calendarDay = (iso: string) => Date.parse(iso.slice(0, 10));

/**
 * Sorts by calendar day; points on the same day keep the order they arrive in.
 * An undated point counts as the day of the ringing ('original'), so it cannot come before it.
 */
export function byDate<T extends { date: string; id?: string }>(points: T[]): T[] {
  const ringed = points.find((p) => p.id === 'original')?.date;
  const day = ({ date }: T) => (ringed && isMissing(date) ? ringed : date).slice(0, 10);
  return [...points].sort((a, b) => day(a).localeCompare(day(b)));
}

export function formatElapsed(fromIso: string, toIso: string): string | null {
  if (isMissing(fromIso) || isMissing(toIso)) return null;
  const days = (calendarDay(toIso) - calendarDay(fromIso)) / DAY_MS;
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
      dateLabel: isMissing(to.date) ? 'Date unknown' : fmtDate(to.date.slice(0, 10)),
      elapsed: formatElapsed(from.date, to.date),
      moves: from.lat !== to.lat || from.lon !== to.lon,
    };
  });
}

export const MAX_LEG_ZOOM = 10;

const FRAME_MS = 600;
const DRAW_MS = 900;
const STILL_MS = 700;
const FINAL_MS = 1200;
const MAX_TOTAL_MS = 15_000;

export interface LegTiming {
  start: number;
  frameMs: number;
  drawMs: number;
}

export interface Timeline {
  legs: LegTiming[];
  finalStart: number;
  total: number;
}

export interface Frame {
  leg: number;
  phase: 'frame' | 'draw' | 'final' | 'done';
  progress: number;
}

export function buildTimeline(legs: Leg[]): Timeline {
  const wanted = legs.reduce((sum, leg) => sum + (leg.moves ? FRAME_MS + DRAW_MS : STILL_MS), 0);
  const scale = Math.min(1, (MAX_TOTAL_MS - FINAL_MS) / wanted);
  let start = 0;
  const timings = legs.map((leg) => {
    const timing = {
      start,
      frameMs: leg.moves ? FRAME_MS * scale : 0,
      drawMs: (leg.moves ? DRAW_MS : STILL_MS) * scale,
    };
    start += timing.frameMs + timing.drawMs;
    return timing;
  });
  return { legs: timings, finalStart: start, total: start + FINAL_MS };
}

export function frameAt({ legs, finalStart, total }: Timeline, ms: number): Frame {
  const last = legs.length - 1;
  if (ms >= total) return { leg: last, phase: 'done', progress: 1 };
  if (ms >= finalStart) return { leg: last, phase: 'final', progress: 1 };

  const leg = legs.filter((timing) => ms >= timing.start).length - 1;
  const { start, frameMs, drawMs } = legs[leg];
  const drawing = ms - start - frameMs;
  if (drawing < 0) return { leg, phase: 'frame', progress: 0 };
  return { leg, phase: 'draw', progress: drawing / drawMs };
}

const toMercator = (lat: number) => Math.log(Math.tan(Math.PI / 4 + (lat * Math.PI) / 360));
const fromMercator = (y: number) => ((Math.atan(Math.exp(y)) - Math.PI / 4) * 360) / Math.PI;

/** Interpolates in the map's projection, so the growing line lies on top of the finished one. */
export function pointBetween(from: JourneyPoint, to: JourneyPoint, progress: number): [number, number] {
  const y = toMercator(from.lat) + (toMercator(to.lat) - toMercator(from.lat)) * progress;
  return [fromMercator(y), from.lon + (to.lon - from.lon) * progress];
}

export function shouldReframe({
  isFirstLeg,
  bothVisible,
  currentZoom,
  fitZoom,
}: {
  isFirstLeg: boolean;
  bothVisible: boolean;
  currentZoom: number;
  fitZoom: number;
}): boolean {
  return isFirstLeg || !bothVisible || Math.min(fitZoom, MAX_LEG_ZOOM) - currentZoom >= 2;
}
