import { afterEach, vi } from 'vitest';
import { cleanup } from '@testing-library/react';
import '@testing-library/jest-dom/vitest';

// Node 26 ships an experimental global `localStorage` that is unusable without
// `--localstorage-file` and shadows jsdom's own, leaving it undefined in tests. Install a plain
// in-memory Storage on every Node version so the suite behaves the same locally and in CI.
class MemoryStorage implements Storage {
  private readonly items = new Map<string, string>();

  get length(): number {
    return this.items.size;
  }

  clear(): void {
    this.items.clear();
  }

  getItem(key: string): string | null {
    return this.items.get(key) ?? null;
  }

  key(index: number): string | null {
    return [...this.items.keys()][index] ?? null;
  }

  removeItem(key: string): void {
    this.items.delete(key);
  }

  setItem(key: string, value: string): void {
    this.items.set(key, String(value));
  }
}

vi.stubGlobal('localStorage', new MemoryStorage());

// jsdom does not implement the modal methods of <dialog>; toggling `open` is all the tests need.
if (typeof HTMLDialogElement !== 'undefined' && !HTMLDialogElement.prototype.showModal) {
  HTMLDialogElement.prototype.showModal = function showModal() {
    this.open = true;
  };
  HTMLDialogElement.prototype.close = function close() {
    this.open = false;
  };
}

// jsdom does not implement matchMedia; default to a non-matching query, tests that need a match
// stub it.
if (typeof window.matchMedia !== 'function') {
  window.matchMedia = (query: string): MediaQueryList => ({
    matches: false,
    media: query,
    onchange: null,
    addEventListener: () => {},
    removeEventListener: () => {},
    addListener: () => {},
    removeListener: () => {},
    dispatchEvent: () => false,
  });
}

// jsdom does not implement scrolling an element into view.
if (!('scrollIntoView' in Element.prototype)) {
  Object.assign(Element.prototype, { scrollIntoView: () => {} });
}

// Testing Library's own auto-cleanup only registers when vitest's `globals` option is enabled
// (it gates on a global `afterEach` existing) — this project imports test functions explicitly
// instead, so without this, jsdom's one-document-per-file behaviour would let renders from
// earlier tests in the same file accumulate in the DOM and break queries like
// `getByRole` ("found multiple elements") in any file with more than one render() call.
afterEach(cleanup);
