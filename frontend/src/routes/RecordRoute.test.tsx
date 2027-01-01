import { afterEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import type { InitialEntry } from 'react-router-dom';
import { RecordRoute } from './RecordRoute';
import { SubmittedRoute } from './SubmittedRoute';
import * as api from '../services/api';
import { clearCarriedObserver, peekCarriedObserver, setCarriedObserver } from '../services/carried-observer';

vi.mock('../maps', () => ({ RecordMap: () => null, PinPreviewMap: () => null }));
vi.mock('../services/api', () => ({ submitSighting: vi.fn(), submitSightingBatch: vi.fn() }));

function StateProbe() {
  return <pre data-testid="nav-state">{JSON.stringify(useLocation().state)}</pre>;
}

function renderRoute(entry: InitialEntry, { strict = false }: { strict?: boolean } = {}) {
  return render(
    <MemoryRouter initialEntries={[entry]}>
      <Routes>
        <Route path="/" element={<RecordRoute colours={['Blue', 'Orange']} />} />
        <Route path="/bird/:ring" element={<StateProbe />} />
        <Route path="/submitted" element={<SubmittedRoute />} />
      </Routes>
    </MemoryRouter>,
    { reactStrictMode: strict },
  );
}

const nameInput = () => screen.getByPlaceholderText<HTMLInputElement>('Your name');
const emailInput = () => screen.getByPlaceholderText<HTMLInputElement>('you@example.com');
const ringInput = () => screen.getByPlaceholderText<HTMLInputElement>(/e\.g\. F:J64/);

const repeatEntry = {
  pathname: '/',
  state: { repeatSighting: { ring: 'J64', colour: 'Orange', species: 'Herring Gull' } },
};

afterEach(() => {
  clearCarriedObserver();
  localStorage.clear();
  vi.mocked(api.submitSighting).mockReset();
  vi.mocked(api.submitSightingBatch).mockReset();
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

  async function saveABatch() {
    localStorage.setItem('fh.batchGuideSeen', '1');
    vi.mocked(api.submitSightingBatch).mockResolvedValue({
      results: [
        { index: 0, saved: true, spotId: 7, publicId: '0123456789abcdef' },
        { index: 1, saved: true, spotId: 8, publicId: 'fedcba9876543210' },
      ],
    });
    renderRoute('/');

    await userEvent.click(screen.getByRole('tab', { name: 'Several gulls' }));
    const [first, second] = screen.getAllByPlaceholderText(/e\.g\. F:J64/);
    await userEvent.type(first, 'J64');
    await userEvent.type(second, 'J65');
    await userEvent.type(document.querySelector('input[type="date"]') as HTMLInputElement, '2026-10-01');
    await userEvent.type(screen.getByPlaceholderText(/e\.g\. .*36\.7509/), '36.7509, -4.0527');
    await userEvent.click(screen.getByRole('button', { name: 'Search' }));
    await userEvent.type(nameInput(), 'Ann');
    await userEvent.type(emailInput(), 'ann@example.com');
    await userEvent.click(screen.getByRole('button', { name: 'Save 2 gulls' }));
    await userEvent.click(screen.getByRole('button', { name: 'Confirm and save 2 gulls' }));
    await screen.findByRole('heading', { level: 1, name: 'Your sightings are saved' });
  }

  it('opens the summary after a batch is saved', async () => {
    await saveABatch();

    expect(screen.getByText('Blue J64')).toBeInTheDocument();
    expect(screen.getByText('Blue J65')).toBeInTheDocument();
    expect(api.submitSightingBatch).toHaveBeenCalledTimes(1);
    expect(api.submitSighting).not.toHaveBeenCalled();
  });

  it('keeps the observer details when recording more', async () => {
    await saveABatch();

    await userEvent.click(screen.getByRole('button', { name: 'Record more sightings' }));

    expect(nameInput().value).toBe('Ann');
    expect(emailInput().value).toBe('ann@example.com');
    expect(ringInput().value).toBe('');
    expect(screen.getByRole('checkbox')).not.toBeChecked();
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

describe('RecordRoute account introduction', () => {
  const tree = (offerAccount?: boolean) => (
    <MemoryRouter>
      <RecordRoute colours={['Blue']} offerAccount={offerAccount} />
    </MemoryRouter>
  );
  const introduction = () => screen.queryByRole('dialog', { name: 'New: create a free account' });

  it('introduces accounts on the first visit', () => {
    render(tree(true));

    expect(introduction()).toBeInTheDocument();
  });

  it('does not introduce accounts again once closed', async () => {
    const { unmount } = render(tree(true));
    await userEvent.click(screen.getByRole('button', { name: 'Not now' }));
    expect(introduction()).not.toBeInTheDocument();
    unmount();

    render(tree(true));

    expect(introduction()).not.toBeInTheDocument();
  });

  it('does not introduce accounts unless offered', () => {
    render(tree());

    expect(introduction()).not.toBeInTheDocument();
  });

  it('closes the introduction for good when someone signs in', () => {
    const { rerender } = render(tree(true));
    expect(introduction()).toBeInTheDocument();

    rerender(tree(false));
    expect(introduction()).not.toBeInTheDocument();
    rerender(tree(true));

    expect(introduction()).not.toBeInTheDocument();
  });
});
