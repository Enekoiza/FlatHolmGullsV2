import { describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { App } from './App';

vi.mock('./services/api', () => ({
  isAuthenticated: () => false,
  setUnauthorizedHandler: () => {},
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
