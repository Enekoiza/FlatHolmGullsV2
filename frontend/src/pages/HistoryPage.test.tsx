import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { HistoryPage } from './HistoryPage';
import * as api from '../services/api';

vi.mock('../services/api');
vi.mock('../components/PageMeta', () => ({ PageMeta: () => null }));

const sighting = (spotId: number, ring: string, sentWithAccount: boolean): api.HistoryItem => ({
  spotId,
  ring,
  birdPublicId: `bird-${spotId}`,
  species: 'Herring Gull',
  date: '01/10/2026',
  ts: '2026-10-01T10:00:00Z',
  placeName: 'Cardiff',
  isAlive: true,
  sentWithAccount,
});

const renderPage = () =>
  render(
    <MemoryRouter>
      <HistoryPage />
    </MemoryRouter>,
  );

beforeEach(() => vi.resetAllMocks());

describe('HistoryPage', () => {
  it('says so when there is nothing yet', async () => {
    vi.mocked(api.getHistory).mockResolvedValue([]);
    renderPage();

    expect(await screen.findByText(/no sightings yet/i)).toBeInTheDocument();
  });

  it('reports a failure to load', async () => {
    vi.mocked(api.getHistory).mockRejectedValue(new Error('Server unavailable'));
    renderPage();

    expect(await screen.findByRole('alert')).toHaveTextContent('Server unavailable');
  });

  it('marks the sightings sent without signing in, and only those can be disowned', async () => {
    vi.mocked(api.getHistory).mockResolvedValue([sighting(1, 'J64', true), sighting(2, 'K12', false)]);
    renderPage();

    const [mine, anonymous] = await screen.findAllByRole('listitem');
    expect(within(mine).queryByRole('button', { name: /not mine/i })).not.toBeInTheDocument();
    expect(within(anonymous).getByText(/without signing in/i)).toBeInTheDocument();
    expect(within(anonymous).getByRole('button', { name: /not mine/i })).toBeInTheDocument();
  });

  it('asks before removing the email, then drops the sighting from the list', async () => {
    vi.mocked(api.getHistory).mockResolvedValue([sighting(2, 'K12', false)]);
    renderPage();

    await userEvent.click(await screen.findByRole('button', { name: /not mine/i }));
    expect(api.disownSighting).not.toHaveBeenCalled();
    await userEvent.click(screen.getByRole('button', { name: 'Remove my email' }));

    expect(api.disownSighting).toHaveBeenCalledWith(2);
    expect(await screen.findByText(/no sightings yet/i)).toBeInTheDocument();
  });

  it('shows the sighting date exactly as the API sends it', async () => {
    vi.mocked(api.getHistory).mockResolvedValue([
      { ...sighting(1, 'J64', true), date: '05/12/2026', placeName: null },
      { ...sighting(2, 'K12', true), date: '25/12/2026', placeName: null },
    ]);
    renderPage();

    const [first, second] = await screen.findAllByRole('listitem');
    expect(within(first).getByText('05/12/2026')).toBeInTheDocument();
    expect(within(second).getByText('25/12/2026')).toBeInTheDocument();
  });

  it('shows the dash for an unknown date', async () => {
    vi.mocked(api.getHistory).mockResolvedValue([{ ...sighting(2, 'K12', false), date: '—', placeName: null }]);
    renderPage();

    expect(await screen.findByText('—')).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: /not mine/i }));
    expect(screen.getByRole('dialog')).toHaveTextContent('the sighting of K12. The sighting itself stays');
  });

  it('shows the same date when asking to remove the email', async () => {
    vi.mocked(api.getHistory).mockResolvedValue([{ ...sighting(2, 'K12', false), date: '05/12/2026' }]);
    renderPage();

    await userEvent.click(await screen.findByRole('button', { name: /not mine/i }));

    expect(screen.getByRole('dialog')).toHaveTextContent('the sighting of K12 on 05/12/2026.');
  });
});
