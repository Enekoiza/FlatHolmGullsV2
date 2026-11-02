// localStorage can throw (Safari private browsing, cookies/storage blocked, some
// embedded webviews) — and this module is on the app's entry import path, so an
// unguarded throw here blanks the whole SPA for every visitor, not just admins.
// Callers fall back to in-memory state when storage is unavailable.
export function safeGet(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

export function safeSet(key: string, value: string): void {
  try {
    localStorage.setItem(key, value);
  } catch {
    // Ignored — the value stays in memory for this session.
  }
}

export function safeRemove(key: string): void {
  try {
    localStorage.removeItem(key);
  } catch {
    // Ignored — see safeSet.
  }
}
