import { afterEach, describe, expect, it, vi } from 'vitest';
import { act, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { BrowserRouter, MemoryRouter, useLocation } from 'react-router-dom';
import { App } from './App';

const session = vi.hoisted(() => ({
  role: null as 'admin' | 'user' | null,
  reject: null as (() => void) | null,
}));

vi.mock('./services/api', () => ({
  isAuthenticated: () => session.role !== null,
  getSessionRole: () => session.role,
  getSession: () => null,
  clearToken: () => {
    session.role = null;
  },
  getAccount: () => Promise.resolve({ firstName: 'Ana', surname: 'Bee', email: 'ana@example.org' }),
  deleteAccount: () => {
    session.role = null;
    return Promise.resolve();
  },
  setUnauthorizedHandler: (handler: (() => void) | null) => {
    session.reject = handler;
  },
  setSessionChangeHandler: () => {},
  endExpiredSession: () => {},
  getNews: () => Promise.resolve([]),
  getNotifications: () => Promise.resolve({ total: 0, notifications: [] }),
  getRingColours: () => Promise.resolve([]),
  recordVisit: () => Promise.resolve(),
}));

function CurrentPath() {
  return <span data-testid="path">{useLocation().pathname}</span>;
}

function renderAt(path: string) {
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
      <CurrentPath />
    </MemoryRouter>,
  );
}

// What the API client does when a stored token is refused.
const rejectSession = () =>
  act(() => {
    session.role = null;
    session.reject?.();
    return Promise.resolve();
  });

const introduction = () => screen.queryByRole('dialog', { name: 'New: create a free account' });

afterEach(() => {
  session.role = null;
  localStorage.clear();
});

describe('App with a normal user signed in', () => {
  it('does not let a normal user open admin', async () => {
    session.role = 'user';
    renderAt('/admin/overview');

    expect(await screen.findByRole('link', { name: 'Record a sighting' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Admin' })).not.toBeInTheDocument();
    expect(screen.queryByRole('navigation', { name: /admin/i })).not.toBeInTheDocument();
  });

  it('does not show news editing to a normal user', async () => {
    session.role = 'user';
    renderAt('/news');

    expect(await screen.findByRole('heading', { level: 1 })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /add|new/i })).not.toBeInTheDocument();
  });
});

describe('App route loading', () => {
  it('shows a skeleton while a route is loading', async () => {
    renderAt('/privacy');

    expect(screen.getByRole('status')).toHaveTextContent('Loading…');
    expect(await screen.findByRole('heading', { level: 1 })).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });
});

describe('App support route', () => {
  it('serves the support page at /support', async () => {
    renderAt('/support');

    expect(await screen.findByRole('heading', { level: 1, name: 'Support' })).toBeInTheDocument();
  });

  it('links to support from the footer and keeps the developer credit', () => {
    renderAt('/support');

    const footer = within(screen.getByRole('contentinfo'));
    expect(footer.getByRole('link', { name: 'Support' })).toHaveAttribute('href', '/support');
    expect(footer.getByRole('link', { name: 'Developed by Eneko (enizamartin@gmail.com)' })).toHaveAttribute(
      'href',
      'mailto:enizamartin@gmail.com',
    );
  });
});

describe('App with a rejected session', () => {
  it('stays on the record form', async () => {
    session.role = 'admin';
    renderAt('/');

    await rejectSession();

    expect(screen.getByTestId('path')).toHaveTextContent(/^\/$/);
    expect(screen.queryByRole('link', { name: 'Admin' })).not.toBeInTheDocument();
  });

  it('asks to sign in again on a private page', async () => {
    session.role = 'user';
    renderAt('/account');

    await rejectSession();

    expect(screen.getByTestId('path')).toHaveTextContent('/login');
    expect(await screen.findByText(/session has expired/i)).toBeInTheDocument();
  });
});

describe('App when leaving an account', () => {
  // The browser router navigates in a transition, which a memory router does not reproduce.
  function renderAccount() {
    session.role = 'user';
    window.history.pushState({}, '', '/account');
    render(
      <BrowserRouter>
        <App />
      </BrowserRouter>,
    );
  }

  it('introduces accounts to a signed-out visitor', () => {
    renderAt('/');

    expect(introduction()).toBeInTheDocument();
  });

  it('does not introduce accounts to an administrator', () => {
    session.role = 'admin';
    renderAt('/');

    expect(introduction()).not.toBeInTheDocument();
  });

  it('returns to the record form after logging out', async () => {
    renderAccount();

    await userEvent.click((await screen.findAllByRole('button', { name: /log ?out/i }))[0]);

    expect(window.location.pathname).toBe('/');
    expect(introduction()).not.toBeInTheDocument();
  });

  it('returns to the record form after deleting the account', async () => {
    renderAccount();

    await userEvent.click(await screen.findByRole('button', { name: 'Delete my account' }));
    const dialog = within(screen.getByRole('dialog'));
    await userEvent.type(dialog.getByLabelText('Your password'), 'the password');
    await userEvent.click(dialog.getByRole('button', { name: 'Delete account' }));

    expect(window.location.pathname).toBe('/');
    expect(introduction()).not.toBeInTheDocument();
  });
});
