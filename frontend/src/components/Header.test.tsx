import { useEffect } from 'react';
import { beforeEach, describe, expect, it, onTestFinished, vi } from 'vitest';
import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, useNavigate, type NavigateFunction } from 'react-router-dom';
import { Header } from './Header';
import { ADMIN_TABS } from '../data/adminTabs';
import * as api from '../services/api';

vi.mock('../services/api');

beforeEach(() => {
  vi.resetAllMocks();
  vi.mocked(api.getNotifications).mockResolvedValue({ total: 0, notifications: [] });
});

let navigate: NavigateFunction;

function NavigateProbe() {
  const currentNavigate = useNavigate();
  useEffect(() => {
    navigate = currentNavigate;
  });
  return null;
}

function renderHeader({
  signedIn = false,
  role = signedIn ? ('admin' as const) : null,
  path = '/',
  onLogout = vi.fn(),
}: { signedIn?: boolean; role?: 'admin' | 'user' | null; path?: string; onLogout?: () => void } = {}) {
  render(
    <MemoryRouter initialEntries={[path]}>
      <Header role={role} onLogout={onLogout} />
      <NavigateProbe />
      <p>Page content</p>
      <button type="button">Page action</button>
    </MemoryRouter>,
  );
}

function renderHomeLink() {
  renderHeader();

  return screen.getByRole('link', { name: /Flat Holm Gulls/ });
}

function menuButton() {
  return screen.getByRole('button', { name: 'Menu' });
}

function menu() {
  return document.getElementById(menuButton().getAttribute('aria-controls') ?? '');
}

function expectMenuOpen() {
  expect(menuButton()).toHaveAttribute('aria-expanded', 'true');
  expect(menu()).not.toHaveClass('hidden');
}

function expectMenuClosed() {
  expect(menuButton()).toHaveAttribute('aria-expanded', 'false');
  expect(menu()).toHaveClass('hidden');
}

describe('Header', () => {
  it('shows the seagull logo inside the home link', () => {
    const homeLink = renderHomeLink();

    expect(homeLink).toHaveAttribute('href', '/');
    expect(homeLink).toHaveTextContent('Flat Holm Gulls');
    expect(homeLink.querySelector('img')).toHaveAttribute('src', '/header-logo.webp');
  });

  it('renders the logo as a decorative image with fixed dimensions', () => {
    const logo = renderHomeLink().querySelector('img');

    expect(logo).toHaveAttribute('alt', '');
    expect(logo).toHaveAttribute('width', '40');
    expect(logo).toHaveAttribute('height', '40');
  });

  it('does not badge News or Statistics as new', () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-11-01T12:00:00'));
    onTestFinished(() => {
      vi.useRealTimers();
    });

    renderHeader();

    expect(screen.getByRole('link', { name: 'News' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Statistics' })).toBeInTheDocument();
  });
});

describe('Header landmarks', () => {
  it.each([false, true])('names both navigation landmarks (signed in: %s)', (signedIn) => {
    renderHeader({ signedIn });

    expect(screen.getAllByRole('navigation')).toHaveLength(2);
    expect(screen.getByRole('navigation', { name: 'Main' })).toContainElement(
      screen.getByRole('link', { name: /Record a sighting/ }),
    );

    const account = screen.getByRole('navigation', { name: 'Account' });
    if (signedIn) {
      expect(account).toContainElement(screen.getByRole('link', { name: 'Admin' }));
      expect(account).toContainElement(screen.getByRole('button', { name: 'Logout' }));
    } else {
      expect(account).toContainElement(screen.getByRole('link', { name: 'Login' }));
    }
  });
});

describe('Header menu button', () => {
  it('renders a collapsed menu button', () => {
    renderHeader();

    expectMenuClosed();
    expect(menuButton()).toHaveClass('lg:hidden');
    expect(menu()).toHaveClass('lg:flex');
  });

  it('opens the menu when the button is pressed', async () => {
    renderHeader();

    await userEvent.click(menuButton());

    expectMenuOpen();
  });

  it('closes the menu when the button is pressed again', async () => {
    renderHeader();

    await userEvent.click(menuButton());
    await userEvent.click(menuButton());

    expectMenuClosed();
  });
});

describe('Header menu contents', () => {
  it('places every visitor link inside the menu', () => {
    renderHeader();

    for (const name of [/Record a sighting/, /Tracking/, /About/, /News/, /Statistics/, /Login/]) {
      expect(menu()).toContainElement(screen.getByRole('link', { name }));
    }
  });

  it('places Admin and Logout inside the menu when signed in', () => {
    renderHeader({ signedIn: true });

    expect(menu()).toContainElement(screen.getByRole('link', { name: 'Admin' }));
    expect(menu()).toContainElement(screen.getByRole('button', { name: 'Logout' }));
  });
});

describe('Header in the admin area', () => {
  it('places admin tabs and actions inside the menu', () => {
    renderHeader({ signedIn: true, path: '/admin/overview' });

    for (const tab of ADMIN_TABS) {
      expect(menu()).toContainElement(screen.getByRole('link', { name: tab.label }));
    }
    expect(menu()).toContainElement(screen.getByRole('link', { name: 'Visit public site' }));
    expect(menu()).toContainElement(screen.getByRole('button', { name: 'Logout' }));
  });

  it.each(['/admin/overview', '/'])('keeps a single notification bell outside the menu on %s', (path) => {
    renderHeader({ signedIn: true, path });

    const bells = screen.getAllByRole('button', { name: /^Notifications/ });

    expect(bells).toHaveLength(1);
    expect(menu()).not.toContainElement(bells[0]);
  });
});

describe('Header menu closing', () => {
  async function openMenu() {
    await userEvent.click(menuButton());
    expectMenuOpen();
  }

  it('closes after choosing a link', async () => {
    renderHeader();
    await openMenu();

    await userEvent.click(screen.getByRole('link', { name: 'About' }));

    expectMenuClosed();
  });

  it('closes when the current page link is chosen', async () => {
    renderHeader({ path: '/about' });
    await openMenu();

    await userEvent.click(screen.getByRole('link', { name: 'About' }));

    expectMenuClosed();
  });

  it('closes after pressing Logout', async () => {
    const onLogout = vi.fn();
    renderHeader({ signedIn: true, onLogout });
    await openMenu();

    await userEvent.click(screen.getByRole('button', { name: 'Logout' }));

    expect(onLogout).toHaveBeenCalledOnce();
    expectMenuClosed();
  });

  it('stays closed after navigating away and back', async () => {
    renderHeader();
    await openMenu();

    await act(async () => {
      await navigate('/about');
    });
    expectMenuClosed();

    await act(async () => {
      await navigate(-1);
    });
    expectMenuClosed();
  });

  it('closes on Escape and restores focus to the menu button', async () => {
    renderHeader();
    await openMenu();
    screen.getByRole('link', { name: 'About' }).focus();

    await userEvent.keyboard('{Escape}');

    expectMenuClosed();
    expect(menuButton()).toHaveFocus();
  });

  it('ignores Escape while focus is elsewhere on the page', async () => {
    renderHeader();
    await openMenu();
    const pageAction = screen.getByRole('button', { name: 'Page action' });
    // A modal dialog holds focus inside itself the same way.
    act(() => pageAction.focus());

    await userEvent.keyboard('{Escape}');

    expectMenuOpen();
    expect(pageAction).toHaveFocus();
  });

  it('closes on Escape when nothing has focus', async () => {
    renderHeader();
    await openMenu();
    act(() => (document.activeElement as HTMLElement).blur());

    await userEvent.keyboard('{Escape}');

    expectMenuClosed();
    expect(menuButton()).toHaveFocus();
  });

  it.each(['{Enter}', ' '])('closes when the bell is activated from the keyboard with %s', async (key) => {
    renderHeader({ signedIn: true });
    await openMenu();
    act(() => screen.getByRole('button', { name: /^Notifications/ }).focus());

    await userEvent.keyboard(key);

    expectMenuClosed();
    expect(await screen.findByText("You're all caught up.")).toBeInTheDocument();
  });

  it.each(['{Enter}', ' '])('closes the bell panel when the menu is opened from the keyboard with %s', async (key) => {
    renderHeader({ signedIn: true });
    await userEvent.click(screen.getByRole('button', { name: /^Notifications/ }));
    expect(await screen.findByText("You're all caught up.")).toBeInTheDocument();
    act(() => menuButton().focus());

    await userEvent.keyboard(key);

    expectMenuOpen();
    expect(screen.queryByText("You're all caught up.")).not.toBeInTheDocument();
  });

  it('closes on a press outside the header', async () => {
    renderHeader();
    await openMenu();

    await userEvent.click(screen.getByText('Page content'));

    expectMenuClosed();
  });

  it('stays open on a press inside the menu that chooses nothing', async () => {
    renderHeader();
    await openMenu();

    await userEvent.click(menu()!);

    expectMenuOpen();
  });

  it('closes when the notification bell is pressed and leaves only the bell panel open', async () => {
    renderHeader({ signedIn: true });
    await openMenu();

    await userEvent.click(screen.getByRole('button', { name: /^Notifications/ }));

    expectMenuClosed();
    expect(await screen.findByText("You're all caught up.")).toBeInTheDocument();

    await userEvent.keyboard('{Escape}');

    expect(menuButton()).not.toHaveFocus();
  });

  function stubMediaQuery() {
    const listeners = new Set<(e: MediaQueryListEvent) => void>();
    const fakeList = {
      matches: false,
      addEventListener: (_type: string, listener: (e: MediaQueryListEvent) => void) => {
        listeners.add(listener);
      },
      removeEventListener: (_type: string, listener: (e: MediaQueryListEvent) => void) => {
        listeners.delete(listener);
      },
    } as unknown as MediaQueryList;
    const spy = vi.spyOn(window, 'matchMedia').mockReturnValue(fakeList);
    onTestFinished(() => spy.mockRestore());

    const change = (matches: boolean) =>
      act(() => listeners.forEach((l) => l({ matches } as MediaQueryListEvent)));

    return { spy, listeners, change };
  }

  it('closes when the viewport widens past the lg breakpoint', async () => {
    const { spy, listeners, change } = stubMediaQuery();
    renderHeader();
    await openMenu();
    expect(spy).toHaveBeenCalledWith('(min-width: 64rem)');

    change(true);

    expectMenuClosed();
    expect(listeners.size).toBe(0);
  });

  it('stays open when the breakpoint change event does not match', async () => {
    const { listeners, change } = stubMediaQuery();
    renderHeader();
    await openMenu();
    expect(listeners.size).toBe(1);

    change(false);

    expectMenuOpen();
  });
});

describe('Header for a normal user', () => {
  it('shows neither the admin link nor the notification bell', () => {
    renderHeader({ role: 'user' });

    expect(screen.queryByRole('link', { name: 'Admin' })).not.toBeInTheDocument();
    expect(api.getNotifications).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: 'Logout' })).toBeInTheDocument();
  });
});

describe('Header account links', () => {
  it('offers History and My account to a signed-in user only', () => {
    renderHeader({ role: 'user' });

    expect(screen.getByRole('link', { name: 'History' })).toHaveAttribute('href', '/history');
    expect(screen.getByRole('link', { name: 'My account' })).toHaveAttribute('href', '/account');
  });

  it.each([null, 'admin' as const])('shows no History link for role %s', (role) => {
    renderHeader({ role });

    expect(screen.queryByRole('link', { name: 'History' })).not.toBeInTheDocument();
  });
});
