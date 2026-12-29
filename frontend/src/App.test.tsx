import { afterEach, describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { App } from './App';

const session = vi.hoisted(() => ({ role: null as 'admin' | 'user' | null }));

vi.mock('./services/api', () => ({
  isAuthenticated: () => session.role !== null,
  getSessionRole: () => session.role,
  getSession: () => null,
  setUnauthorizedHandler: () => {},
  setSessionChangeHandler: () => {},
  getNews: () => Promise.resolve([]),
  getNotifications: () => Promise.resolve({ total: 0, notifications: [] }),
  getRingColours: () => Promise.resolve([]),
  recordVisit: () => Promise.resolve(),
}));

function renderAt(path: string) {
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  );
}

afterEach(() => {
  session.role = null;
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
