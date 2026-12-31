import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { AdminPage } from './AdminPage';
import { ADMIN_TABS } from '../data/adminTabs';
import * as api from '../services/api';

vi.mock('../services/api', async (importOriginal) => ({
  ...(await importOriginal<typeof api>()),
  getAdminSightings: vi.fn(),
  getAdminObservers: vi.fn(),
  deleteObserver: vi.fn(),
}));
vi.mock('../maps', () => ({ AdminMap: () => null }));

const noop = () => {};

beforeEach(() => vi.resetAllMocks());

describe('AdminPage and accounts', () => {
  it('has a Users tab', () => {
    expect(ADMIN_TABS.map((t) => t.label)).toContain('Users');
  });

  it("asks for one account's sightings and offers to show all", async () => {
    vi.mocked(api.getAdminSightings).mockResolvedValue({ items: [], totalCount: 0 } as unknown as api.SightingsPage);
    render(
      <MemoryRouter>
        <AdminPage tab="sightings" sightingsUserId="u1" ringColours={[]} onToggleColour={noop} onOpenSighting={noop} />
      </MemoryRouter>,
    );

    expect(await screen.findByRole('link', { name: 'Show all sightings' })).toBeInTheDocument();
    expect(api.getAdminSightings).toHaveBeenCalledWith(1, 200, 'u1');
  });

  it('points to Users when an observer has an account', async () => {
    vi.mocked(api.getAdminObservers).mockResolvedValue([
      { name: 'Ana', email: 'ana@example.org', sightings: 1 },
    ] as unknown as Awaited<ReturnType<typeof api.getAdminObservers>>);
    vi.mocked(api.deleteObserver).mockRejectedValue(new api.ApiError('Conflict', 409, {}, 'observer_has_account'));
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    render(<AdminPage tab="observers" ringColours={[]} onToggleColour={noop} onOpenSighting={noop} />);

    await userEvent.click(await screen.findByRole('button', { name: /remove|delete/i }));

    expect(await screen.findByText(/manage it under Users/i)).toBeInTheDocument();
  });
});
