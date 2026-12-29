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
  date: '2026-10-01',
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
});
