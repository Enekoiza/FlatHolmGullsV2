import { afterEach, describe, expect, it } from 'vitest';
import { clearCarriedObserver, peekCarriedObserver, setCarriedObserver } from './carried-observer';

afterEach(() => clearCarriedObserver());

describe('carried observer', () => {
  it('returns the details that were set', () => {
    setCarriedObserver({ observer: 'Ann', email: 'ann@example.com' });
    expect(peekCarriedObserver()).toEqual({ observer: 'Ann', email: 'ann@example.com' });
  });

  it('keeps the details when peeked', () => {
    setCarriedObserver({ observer: 'Ann', email: 'ann@example.com' });
    peekCarriedObserver();
    expect(peekCarriedObserver()).not.toBeNull();
  });

  it('returns null once cleared', () => {
    setCarriedObserver({ observer: 'Ann', email: 'ann@example.com' });
    clearCarriedObserver();
    expect(peekCarriedObserver()).toBeNull();
  });
});
