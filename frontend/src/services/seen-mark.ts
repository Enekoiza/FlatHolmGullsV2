import { safeGet, safeSet } from './storage';

/** A "shown once per browser" mark, kept in local storage. */
export function createSeenMark(key: string) {
  // Stands in for the stored mark when storage is unavailable, so it still counts once per visit.
  let seenThisVisit = false;

  return {
    hasSeen: (): boolean => seenThisVisit || safeGet(key) !== null,
    markSeen: (): void => {
      safeSet(key, '1');
      if (safeGet(key) === null) seenThisVisit = true;
    },
  };
}
