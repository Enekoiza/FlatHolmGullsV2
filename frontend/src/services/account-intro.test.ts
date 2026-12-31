import { beforeEach, describe, expect, it, vi } from 'vitest';

const load = () => import('./account-intro');

describe('account introduction mark', () => {
  beforeEach(() => {
    vi.resetModules();
    localStorage.clear();
  });

  it('is unseen at first', async () => {
    const { hasSeenAccountIntro } = await load();

    expect(hasSeenAccountIntro()).toBe(false);
  });

  it('remembers it was seen', async () => {
    (await load()).markAccountIntroSeen();
    vi.resetModules();

    expect((await load()).hasSeenAccountIntro()).toBe(true);
    expect(localStorage.getItem('fh.accountIntroSeen')).toBe('1');
  });

  it('remembers it for this visit when storage is unavailable', async () => {
    const setItem = vi.spyOn(localStorage, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    const { hasSeenAccountIntro, markAccountIntroSeen } = await load();

    markAccountIntroSeen();

    expect(hasSeenAccountIntro()).toBe(true);
    setItem.mockRestore();
  });
});
