import { afterEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import type { InitialEntry } from 'react-router-dom';
import { RecordRoute } from './RecordRoute';
import * as api from '../services/api';
import { clearCarriedObserver, peekCarriedObserver, setCarriedObserver } from '../services/carried-observer';

vi.mock('../maps', () => ({ RecordMap: () => null }));
vi.mock('../services/api', () => ({ submitSighting: vi.fn() }));

function StateProbe() {
  return <pre data-testid="nav-state">{JSON.stringify(useLocation().state)}</pre>;
}

function renderRoute(entry: InitialEntry, { strict = false }: { strict?: boolean } = {}) {
  return render(
    <MemoryRouter initialEntries={[entry]}>
      <Routes>
        <Route path="/" element={<RecordRoute colours={['Blue', 'Orange']} />} />
        <Route path="/bird/:ring" element={<StateProbe />} />
      </Routes>
    </MemoryRouter>,
    { reactStrictMode: strict },
  );
}

const nameInput = () => screen.getByPlaceholderText('Your name') as HTMLInputElement;
const emailInput = () => screen.getByPlaceholderText('you@example.com') as HTMLInputElement;
const ringInput = () => screen.getByPlaceholderText(/e\.g\. F:J64/) as HTMLInputElement;

const repeatEntry = {
  pathname: '/',
  state: { repeatSighting: { ring: 'J64', colour: 'Orange', species: 'Herring Gull' } },
};

afterEach(() => {
  clearCarriedObserver();
  localStorage.clear();
  vi.mocked(api.submitSighting).mockReset();
});

describe('RecordRoute observer handoff', () => {
  it.each([
    { mode: 'without StrictMode', strict: false },
    { mode: 'under StrictMode', strict: true },
  ])('uses the in-memory name and email once ($mode)', ({ strict }) => {
    setCarriedObserver({ observer: 'Ann', email: 'ann@example.com' });
    const { unmount } = renderRoute(repeatEntry, { strict });

    expect(ringInput().value).toBe('J64');
    expect(nameInput().value).toBe('Ann');
    expect(emailInput().value).toBe('ann@example.com');
    expect((document.querySelector('input[type="date"]') as HTMLInputElement).value).toBe('');
    expect(screen.getByRole('checkbox')).not.toBeChecked();
    expect(peekCarriedObserver()).toBeNull();

    unmount();
    renderRoute(repeatEntry, { strict });

    expect(ringInput().value).toBe('J64');
    expect(nameInput().value).toBe('');
  });

  it('ignores and discards the handoff without router state', () => {
    setCarriedObserver({ observer: 'Ann', email: 'ann@example.com' });
    renderRoute('/');

    expect(nameInput().value).toBe('');
    expect(peekCarriedObserver()).toBeNull();
  });

  it('passes the submission id to the API', async () => {
    vi.mocked(api.submitSighting).mockResolvedValue({ publicId: '0123456789abcdef', spotId: 7 } as Awaited<
      ReturnType<typeof api.submitSighting>
    >);
    renderRoute('/');

    await userEvent.type(ringInput(), 'J64');
    await userEvent.type(document.querySelector('input[type="date"]') as HTMLInputElement, '2026-10-01');
    await userEvent.type(screen.getByPlaceholderText(/e\.g\. .*36\.7509/), '36.7509, -4.0527');
    await userEvent.click(screen.getByRole('button', { name: 'Search' }));
    await userEvent.click(screen.getByRole('button', { name: 'Save sighting' }));

    await screen.findByTestId('nav-state');
    expect(vi.mocked(api.submitSighting).mock.calls[0][0].submissionId).toEqual(expect.any(String));
  });

  it('keeps name and email out of router state', async () => {
    vi.mocked(api.submitSighting).mockResolvedValue({ publicId: '0123456789abcdef', spotId: 7 } as Awaited<
      ReturnType<typeof api.submitSighting>
    >);
    renderRoute('/');

    await userEvent.type(ringInput(), 'J64');
    await userEvent.type(document.querySelector('input[type="date"]') as HTMLInputElement, '2026-10-01');
    await userEvent.type(screen.getByPlaceholderText(/e\.g\. .*36\.7509/), '36.7509, -4.0527');
    await userEvent.click(screen.getByRole('button', { name: 'Search' }));
    await userEvent.type(nameInput(), 'Ann');
    await userEvent.type(emailInput(), 'ann@example.com');
    await userEvent.click(screen.getByRole('button', { name: 'Save sighting' }));

    const probe = await screen.findByTestId('nav-state');
    const text = probe.textContent ?? '';
    expect(JSON.parse(text)).toEqual({
      newSpotId: 7,
      repeatSighting: { ring: 'J64', colour: 'Blue', species: 'Lesser Black-backed Gull' },
    });
    expect(text).not.toContain('Ann');
    expect(text).not.toContain('ann@example.com');
    expect(peekCarriedObserver()).toEqual({ observer: 'Ann', email: 'ann@example.com' });
  });
});
