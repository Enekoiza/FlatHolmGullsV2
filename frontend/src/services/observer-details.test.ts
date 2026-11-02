import { afterEach, describe, expect, it, vi } from 'vitest';
import { clearObserverDetails, loadObserverDetails, saveObserverDetails } from './observer-details';

afterEach(() => {
  vi.restoreAllMocks();
  localStorage.clear();
});

describe('observer details', () => {
  it('returns null when nothing has been stored', () => {
    expect(loadObserverDetails()).toBeNull();
  });

  it('round-trips the saved name and email', () => {
    saveObserverDetails({ observer: 'Ann', email: 'ann@example.com' });
    expect(loadObserverDetails()).toEqual({ observer: 'Ann', email: 'ann@example.com' });
  });

  it('forgets the details once cleared', () => {
    saveObserverDetails({ observer: 'Ann', email: 'ann@example.com' });
    clearObserverDetails();
    expect(loadObserverDetails()).toBeNull();
  });

  it('treats corrupt stored data as nothing stored', () => {
    localStorage.setItem('fh.observerDetails', '{not json');
    expect(loadObserverDetails()).toBeNull();
  });

  it('survives storage that throws', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    expect(loadObserverDetails()).toBeNull();
    expect(() => saveObserverDetails({ observer: 'Ann', email: 'a@b.co' })).not.toThrow();
  });
});
