import { safeGet, safeSet } from './storage';

const KEY = 'fh.journeyAnimation';

/** Holds the choice for this visit when the browser blocks storage. */
let chosen: boolean | null = null;

export function loadJourneyPreference(): boolean {
  const saved = safeGet(KEY);
  if (saved != null) return saved === 'on';
  return chosen ?? !window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

export function saveJourneyPreference(on: boolean): void {
  chosen = on;
  safeSet(KEY, on ? 'on' : 'off');
}
