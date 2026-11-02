import type { ObserverDetails } from './observer-details';

// Hands the observer's name and email from a just-saved sighting to the next "Add another
// sighting of this bird" form. Kept in memory only, never in router state, so it is gone after
// a reload and is never written to the browser history.
let carried: ObserverDetails | null = null;

export function setCarriedObserver(details: ObserverDetails): void {
  carried = details;
}

export function peekCarriedObserver(): ObserverDetails | null {
  return carried;
}

export function clearCarriedObserver(): void {
  carried = null;
}
