import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, render, screen } from '@testing-library/react';
import { MemoryRouter, useLocation } from 'react-router-dom';

const MINUTE = 60_000;

function CurrentPath() {
  return <span data-testid="path">{useLocation().pathname}</span>;
}

// The real API client, loaded afresh so that it reads the stored session.
async function renderSignedInAt(path: string) {
  localStorage.setItem('fhg_token', 'the-token');
  localStorage.setItem('fhg_token_expiry', new Date(Date.now() + 5 * MINUTE).toISOString());
  localStorage.setItem('fhg_session', JSON.stringify({ role: 'user', email: 'ana@example.org' }));
  vi.resetModules();
  const { App } = await import('./App');
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
      <CurrentPath />
    </MemoryRouter>,
  );
}

const waitPastExpiry = () =>
  act(async () => {
    await vi.advanceTimersByTimeAsync(7 * MINUTE);
  });

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] });
  vi.stubGlobal('fetch', (url: string) => {
    const body = url.endsWith('/account') ? { firstName: 'Ana', surname: 'Bee', email: 'ana@example.org' } : [];
    return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
  });
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  localStorage.clear();
});

describe('App when a session expires while the page is open', () => {
  it('drops the account links without leaving a public page', async () => {
    await renderSignedInAt('/');
    expect(await screen.findByRole('link', { name: 'My account' })).toBeInTheDocument();

    await waitPastExpiry();

    expect(screen.getByTestId('path').textContent).toBe('/');
    expect(screen.queryByRole('link', { name: 'My account' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'History' })).not.toBeInTheDocument();
    expect(screen.queryByRole('dialog', { name: 'New: create a free account' })).not.toBeInTheDocument();
  });

  it('sends a private page to the sign in page and says why', async () => {
    await renderSignedInAt('/account');
    expect(await screen.findByRole('heading', { name: 'My account' })).toBeInTheDocument();

    await waitPastExpiry();

    expect(await screen.findByText(/session has expired/i)).toBeInTheDocument();
    expect(screen.getByTestId('path').textContent).toBe('/login');
  });

  it('tells an open sighting form that the session has ended', async () => {
    await renderSignedInAt('/');
    expect(await screen.findByText(/Recording as/)).toBeInTheDocument();

    await waitPastExpiry();

    expect(await screen.findByText(/Your session has ended\. From here on/)).toBeInTheDocument();
    expect(screen.getByPlaceholderText('Your name')).toBeInTheDocument();
  });
});
