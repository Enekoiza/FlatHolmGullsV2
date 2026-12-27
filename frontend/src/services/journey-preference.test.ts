import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

type Module = typeof import('./journey-preference');
let preference: Module;

// The module keeps an in-memory fallback, so every test needs a fresh copy of it.
beforeEach(async () => {
  localStorage.clear();
  vi.resetModules();
  preference = await import('./journey-preference');
});

afterEach(() => {
  vi.restoreAllMocks();
});

const preferReducedMotion = () =>
  vi.spyOn(window, 'matchMedia').mockReturnValue({ matches: true } as MediaQueryList);

describe('journey animation preference', () => {
  it('is on by default', () => {
    expect(preference.loadJourneyPreference()).toBe(true);
  });

  it('is off by default with reduced motion', () => {
    preferReducedMotion();

    expect(preference.loadJourneyPreference()).toBe(false);
  });

  it('prefers the saved choice', () => {
    preferReducedMotion();
    preference.saveJourneyPreference(true);
    expect(preference.loadJourneyPreference()).toBe(true);

    preference.saveJourneyPreference(false);
    expect(preference.loadJourneyPreference()).toBe(false);
  });

  it('remembers the choice when storage is blocked', () => {
    const blocked = () => {
      throw new Error('blocked');
    };
    vi.spyOn(localStorage, 'getItem').mockImplementation(blocked);
    vi.spyOn(localStorage, 'setItem').mockImplementation(blocked);

    preference.saveJourneyPreference(false);

    expect(preference.loadJourneyPreference()).toBe(false);
  });
});
