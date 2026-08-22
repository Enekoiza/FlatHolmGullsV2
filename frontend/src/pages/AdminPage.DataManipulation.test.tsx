import { describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { AdminPage } from './AdminPage';
import * as api from '../services/api';
import type { AdminBird, AdminSpotlog } from '../services/api';

vi.mock('../services/api');

/** A promise the test controls the resolution of, to simulate a save still in flight. */
function deferred<T>() {
  let resolve!: (value: T) => void;
  const promise = new Promise<T>((r) => {
    resolve = r;
  });
  return { promise, resolve };
}

function bird(overrides: Partial<AdminBird> = {}): AdminBird {
  return {
    metalRing: 'GBT00001',
    colourRingCode: 'J64',
    colourRingColour: 'Orange',
    sex: null,
    specie: null,
    alive: true,
    age: null,
    colourRingPosition: null,
    latitude: null,
    longitude: null,
    gridRef: null,
    placeName: null,
    ringedDateUtc: null,
    ringedDateDisplay: null,
    aliveManualOverride: false,
    aliveOverrideSetUtc: null,
    ...overrides,
  };
}

function spotlog(overrides: Partial<AdminSpotlog> = {}): AdminSpotlog {
  return {
    spotId: 1,
    ts: '2026-01-01T00:00:00Z',
    sightedDateDisplay: '01/01/2026',
    submissionTs: null,
    latitude: 51.3,
    longitude: -3.1,
    email: null,
    gridRef: null,
    placeName: null,
    age: null,
    notes: 'original notes',
    isAlive: true,
    photoCount: 0,
    ...overrides,
  };
}

const noop = () => {};

describe('DataManipulation (via AdminPage tab="data-manipulation")', () => {
  it('disables the results list while a save is in flight, so a stale response cannot apply to the wrong bird', async () => {
    const user = userEvent.setup();
    const birdA = bird({ metalRing: 'GBT00001' });
    const birdB = bird({ metalRing: 'GBT00002', colourRingCode: 'K99' });
    vi.mocked(api.searchAdminBirds).mockResolvedValue([birdA, birdB]);
    vi.mocked(api.listAdminSpotlogs).mockResolvedValue([]);
    const saveGate = deferred<AdminBird>();
    vi.mocked(api.updateAdminBird).mockReturnValue(saveGate.promise);

    render(<AdminPage tab="data-manipulation" ringColours={[]} onToggleColour={noop} onOpenSighting={noop} />);

    await user.type(screen.getByPlaceholderText('e.g. GBT12345 or F:J64'), 'GBT');
    await user.click(screen.getByRole('button', { name: 'Search' }));
    await waitFor(() => screen.getByText('2 birds match — pick one'));

    await user.click(screen.getByText('GBT00001'));
    await waitFor(() => expect(api.listAdminSpotlogs).toHaveBeenCalledWith('GBT00001'));

    await user.click(screen.getByRole('button', { name: 'Save changes' }));

    // While the save is still pending, the other bird in the results list must be unclickable —
    // this is what stops its stale response from ever landing on the wrong bird's panel.
    const otherBirdButton = screen.getByText('GBT00002').closest('button');
    expect(otherBirdButton).toBeDisabled();

    saveGate.resolve(birdA);
    await waitFor(() => expect(otherBirdButton).not.toBeDisabled());
  });

  it('disables sighting fields while a save is in flight, so typed edits cannot be lost or sent stale', async () => {
    const user = userEvent.setup();
    const onlyBird = bird();
    vi.mocked(api.searchAdminBirds).mockResolvedValue([onlyBird]);
    vi.mocked(api.listAdminSpotlogs).mockResolvedValue([spotlog()]);
    vi.mocked(api.updateAdminBird).mockResolvedValue(onlyBird);
    const spotlogSaveGate = deferred<AdminSpotlog>();
    vi.mocked(api.updateAdminSpotlog).mockReturnValue(spotlogSaveGate.promise);

    render(<AdminPage tab="data-manipulation" ringColours={[]} onToggleColour={noop} onOpenSighting={noop} />);

    await user.type(screen.getByPlaceholderText('e.g. GBT12345 or F:J64'), 'GBT00001');
    await user.click(screen.getByRole('button', { name: 'Search' }));
    const notesField = await screen.findByDisplayValue('original notes');

    await user.clear(notesField);
    await user.type(notesField, 'a correction typed just before saving');
    await user.click(screen.getByRole('button', { name: 'Save changes' }));

    // The field must be disabled the instant the save starts — nothing typed from this point can
    // be captured by a stale pre-save snapshot, because nothing can be typed at all.
    await waitFor(() => expect(notesField).toBeDisabled());

    spotlogSaveGate.resolve(spotlog({ notes: 'a correction typed just before saving' }));
    await waitFor(() => expect(notesField).not.toBeDisabled());
  });
});
