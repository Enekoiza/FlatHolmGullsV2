import { safeGet, safeSet } from './storage';

const KEY = 'fh.batchGuideSeen';

// Stands in for the stored mark when storage is unavailable, so the guide still shows only once
// per visit.
let seenThisVisit = false;

export const hasSeenBatchGuide = (): boolean => seenThisVisit || safeGet(KEY) !== null;

export function markBatchGuideSeen(): void {
  safeSet(KEY, '1');
  if (safeGet(KEY) === null) seenThisVisit = true;
}
