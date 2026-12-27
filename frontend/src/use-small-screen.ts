import { useSyncExternalStore } from 'react';

/** Below Tailwind's `lg`, where the record page stacks the map above the history. */
const QUERY = '(max-width: 1023.98px)';

function subscribe(onChange: () => void) {
  const media = window.matchMedia(QUERY);
  media.addEventListener('change', onChange);
  return () => media.removeEventListener('change', onChange);
}

export function useSmallScreen(): boolean {
  return useSyncExternalStore(subscribe, () => window.matchMedia(QUERY).matches);
}
