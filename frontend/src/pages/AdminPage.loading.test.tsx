import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { AdminPage } from './AdminPage';
import * as api from '../services/api';
import type { AdminTab } from '../types';

vi.mock('../services/api');
vi.mock('../maps', () => ({ AdminMap: () => null }));

const noop = () => {};

beforeEach(() => {
  vi.resetAllMocks();
});

function renderTab(tab: AdminTab) {
  render(<AdminPage tab={tab} ringColours={[]} onToggleColour={noop} onOpenSighting={noop} />);
}

describe('AdminPage loading states', () => {
  it('shows the overview once it has loaded', async () => {
    vi.mocked(api.getAdminOverview).mockResolvedValue({
      ringedGulls: 12,
      totalSightings: 34,
      observers: 5,
      distinctVisitorsLastWeek: 6,
      sightingsLast30Days: 7,
      recent: [],
    });

    renderTab('overview');

    expect(screen.getByRole('status')).toHaveTextContent('Loading…');
    expect(screen.getByRole('heading', { name: 'Overview' })).toBeInTheDocument();
    expect(await screen.findByText('Ringed gulls')).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it.each([
    ['observers', () => vi.mocked(api.getAdminObservers).mockResolvedValue([])],
    ['subscribers', () => vi.mocked(api.getAdminSubscribers).mockResolvedValue([])],
    ['visitors', () => vi.mocked(api.getAdminVisitors).mockResolvedValue({ total: 0, visitors: [] })],
  ] as const)('shows the %s table once it has loaded', async (tab, arrange) => {
    arrange();

    renderTab(tab);

    expect(screen.getByRole('status')).toHaveTextContent('Loading…');
    expect(await screen.findByRole('table')).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it.each([
    ['overview', () => vi.mocked(api.getAdminOverview).mockRejectedValue(new Error('Overview failed.'))],
    ['observers', () => vi.mocked(api.getAdminObservers).mockRejectedValue(new Error('Observers failed.'))],
  ] as const)('replaces the %s skeleton with the error', async (tab, arrange) => {
    arrange();

    renderTab(tab);

    expect(await screen.findByText(/failed\./)).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it('shows the skeleton again while another page of sightings is fetched', async () => {
    const user = userEvent.setup();
    vi.mocked(api.getAdminSightings)
      .mockResolvedValueOnce({ items: [], totalCount: 400, page: 1, pageSize: 200 })
      .mockReturnValueOnce(new Promise(() => {}));

    renderTab('sightings');
    expect(screen.getByRole('status')).toHaveTextContent('Loading…');
    await screen.findByText('No sightings on this page.');

    await user.click(screen.getByRole('button', { name: 'Next' }));

    expect(screen.getByRole('status')).toHaveTextContent('Loading…');
    expect(api.getAdminSightings).toHaveBeenLastCalledWith(2, 200, undefined);
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled();
  });
});
