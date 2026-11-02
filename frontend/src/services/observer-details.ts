import { safeGet, safeRemove, safeSet } from './storage';

const KEY = 'fh.observerDetails';

export interface ObserverDetails {
  observer: string;
  email: string;
}

/** Returns the details the observer opted to keep on this computer, or null when none are stored. */
export function loadObserverDetails(): ObserverDetails | null {
  const raw = safeGet(KEY);
  if (raw === null) return null;
  try {
    const parsed: unknown = JSON.parse(raw);
    if (typeof parsed !== 'object' || parsed === null) return null;
    const { observer, email } = parsed as Record<string, unknown>;
    return {
      observer: typeof observer === 'string' ? observer : '',
      email: typeof email === 'string' ? email : '',
    };
  } catch {
    return null;
  }
}

export function saveObserverDetails(details: ObserverDetails): void {
  safeSet(KEY, JSON.stringify(details));
}

export function clearObserverDetails(): void {
  safeRemove(KEY);
}
