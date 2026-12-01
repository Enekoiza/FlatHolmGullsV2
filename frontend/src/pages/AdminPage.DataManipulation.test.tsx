import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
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
    photos: [],
    ...overrides,
  };
}

const noop = () => {};

beforeEach(() => {
  vi.resetAllMocks();
});

/** Renders the tab and searches for a single bird, which selects it and lists its sightings. */
async function openBird(rows: AdminSpotlog[], selected: AdminBird = bird()) {
  const user = userEvent.setup();
  vi.mocked(api.searchAdminBirds).mockResolvedValue([selected]);
  vi.mocked(api.listAdminSpotlogs).mockResolvedValue(rows);
  vi.mocked(api.getAdminBird).mockResolvedValue(selected);

  render(<AdminPage tab="data-manipulation" ringColours={[]} onToggleColour={noop} onOpenSighting={noop} />);

  await user.type(screen.getByPlaceholderText('e.g. GBT12345 or F:J64'), selected.metalRing);
  await user.click(screen.getByRole('button', { name: 'Search' }));
  if (rows.length > 0) await screen.findAllByRole('button', { name: /^Edit sighting/ });
  return user;
}

const card = (date: string) => screen.getByRole('button', { name: `Edit sighting of ${date}` });

/** What a card shows; its text sits beside the button that opens it, not inside it. */
const cardContent = (date: string) => card(date).closest('li');

/** A bird's entry in the results list; its metal ring also appears in the open panel. */
const resultButton = (metalRing: string) => screen.getByRole('button', { name: new RegExp(metalRing) });

/** Renders the tab, searches for two birds and selects the first. */
async function openFirstOfTwoBirds(first: AdminBird = bird()) {
  const user = userEvent.setup();
  const second = bird({ metalRing: 'GBT00002', colourRingCode: 'K99' });
  vi.mocked(api.searchAdminBirds).mockResolvedValue([first, second]);
  vi.mocked(api.listAdminSpotlogs).mockResolvedValue([spotlog()]);

  render(<AdminPage tab="data-manipulation" ringColours={[]} onToggleColour={noop} onOpenSighting={noop} />);

  await user.type(screen.getByPlaceholderText('e.g. GBT12345 or F:J64'), 'GBT');
  await user.click(screen.getByRole('button', { name: 'Search' }));
  await screen.findByText('2 birds match — pick one');
  await user.click(resultButton(first.metalRing));
  await screen.findByRole('button', { name: /^Edit sighting/ });
  return user;
}

async function deleteSighting(user: ReturnType<typeof userEvent.setup>) {
  vi.mocked(api.deleteAdminSpotlog).mockResolvedValue();
  await user.click(card('01/01/2026'));
  await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
  await user.click(screen.getByRole('button', { name: 'Confirm delete' }));
}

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

  it('shows a skeleton while a bird’s sightings load', async () => {
    const user = userEvent.setup();
    const pending = deferred<AdminSpotlog[]>();
    vi.mocked(api.searchAdminBirds).mockResolvedValue([bird()]);
    vi.mocked(api.listAdminSpotlogs).mockReturnValue(pending.promise);
    vi.mocked(api.getAdminBird).mockResolvedValue(bird());

    render(<AdminPage tab="data-manipulation" ringColours={[]} onToggleColour={noop} onOpenSighting={noop} />);
    await user.type(screen.getByPlaceholderText('e.g. GBT12345 or F:J64'), 'GBT00001');
    await user.click(screen.getByRole('button', { name: 'Search' }));

    const status = await screen.findByRole('status');
    expect(status).toHaveTextContent('Loading sightings…');
    expect(status).toHaveClass('p-6');
    expect(status.querySelector('[aria-hidden="true"]')).toHaveClass('grid', 'sm:grid-cols-2', 'xl:grid-cols-3');
    pending.resolve([]);
    expect(await screen.findByText('No sightings recorded for this bird.')).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it('shows one card per sighting with its summary', async () => {
    await openBird([
      spotlog({ spotId: 1, placeName: 'East Beach', email: 'ann@example.org', photoCount: 2 }),
      spotlog({ spotId: 2, sightedDateDisplay: '02/02/2026', notes: null, isAlive: false, photoCount: 1 }),
    ]);

    const first = cardContent('01/01/2026');
    expect(first).toHaveTextContent('Alive');
    expect(first).toHaveTextContent('East Beach');
    expect(first).toHaveTextContent('original notes');
    expect(first).toHaveTextContent('ann@example.org');
    expect(first).toHaveTextContent('2 photos');
    const second = cardContent('02/02/2026');
    expect(second).toHaveTextContent('Dead');
    expect(second).toHaveTextContent('1 photo');
    expect(second).not.toHaveTextContent('original notes');
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
    expect(screen.queryByDisplayValue('original notes')).not.toBeInTheDocument();
  });

  const twoPhotos = () =>
    spotlog({
      photoCount: 2,
      photos: [
        { id: 1, photoName: 'one.jpg', url: '/photos/one.jpg', spotId: 1 },
        { id: 2, photoName: 'two.jpg', url: '/photos/two.jpg', spotId: 1 },
      ],
    });

  it('offers to view the photos of a sighting that has them', async () => {
    const single = spotlog({
      spotId: 2,
      sightedDateDisplay: '02/02/2026',
      photoCount: 1,
      photos: [{ id: 3, photoName: 'three.jpg', url: '/photos/three.jpg', spotId: 2 }],
    });
    await openBird([twoPhotos(), single]);

    expect(screen.getByRole('button', { name: 'View 2 photos' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'View 1 photo' })).toBeInTheDocument();
  });

  it('offers no photo button for a sighting without photos', async () => {
    await openBird([twoPhotos(), spotlog({ spotId: 2, sightedDateDisplay: '02/02/2026' })]);

    expect(screen.getAllByRole('button', { name: /^View \d+ photo/ })).toHaveLength(1);
    expect(cardContent('02/02/2026')).toHaveTextContent('No photos');
  });

  it('shows a sighting’s photos without opening the editor', async () => {
    vi.mocked(api.photoUrl).mockImplementation((photo) => `https://api.test${photo.url}`);
    const user = await openBird([twoPhotos()]);

    await user.click(screen.getByRole('button', { name: 'View 2 photos' }));

    const sources = screen.getAllByRole('img', { name: 'Sighting' }).map((img) => img.getAttribute('src'));
    expect(sources).toEqual(['https://api.test/photos/one.jpg', 'https://api.test/photos/two.jpg']);
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('closes the photo viewer with Close and Escape', async () => {
    const user = await openBird([twoPhotos()]);
    const dismissals = [
      () => user.click(screen.getByRole('button', { name: 'Close' })),
      () => user.keyboard('{Escape}'),
    ];

    for (const dismiss of dismissals) {
      await user.click(screen.getByRole('button', { name: 'View 2 photos' }));
      expect(screen.getAllByRole('img', { name: 'Sighting' })).toHaveLength(2);
      await dismiss();
      expect(screen.queryByRole('img', { name: 'Sighting' })).not.toBeInTheDocument();
    }
  });

  it('keeps photos viewable while the cards are disabled', async () => {
    const user = await openBird([twoPhotos()]);
    vi.mocked(api.updateAdminBird).mockReturnValue(deferred<AdminBird>().promise);

    await user.click(screen.getByRole('button', { name: 'Save changes' }));

    expect(card('01/01/2026')).toBeDisabled();
    await user.click(screen.getByRole('button', { name: 'View 2 photos' }));
    expect(screen.getAllByRole('img', { name: 'Sighting' })).toHaveLength(2);
  });

  it('shows only the count when no photo list is sent', async () => {
    // An API that predates the photo list leaves the property out altogether.
    const older = spotlog({ photoCount: 2 });
    delete older.photos;
    await openBird([older]);

    expect(cardContent('01/01/2026')).toHaveTextContent('2 photos');
    expect(screen.queryByRole('button', { name: /^View \d+ photo/ })).not.toBeInTheDocument();
  });

  it('falls back to coordinates when there is no place name', async () => {
    await openBird([spotlog({ placeName: null })]);

    expect(cardContent('01/01/2026')).toHaveTextContent('51.30000, -3.10000');
  });

  it('opens a dialog prefilled with the clicked sighting', async () => {
    const user = await openBird([
      spotlog({
        submissionTs: '2026-01-02T10:30:00Z',
        email: 'ann@example.org',
        gridRef: 'ST2264',
        placeName: 'East Beach',
        age: 'Adult',
        isAlive: false,
      }),
    ]);

    await user.click(card('01/01/2026'));

    const dialog = within(screen.getByRole('dialog', { name: 'Sighting of 01/01/2026' }));
    expect(dialog.getByLabelText('Date')).toHaveValue('2026-01-01');
    expect(dialog.getByLabelText('Status')).toHaveValue('dead');
    expect(dialog.getByLabelText('Latitude')).toHaveValue('51.3');
    expect(dialog.getByLabelText('Longitude')).toHaveValue('-3.1');
    expect(dialog.getByLabelText('Place name')).toHaveValue('East Beach');
    expect(dialog.getByLabelText('Grid reference')).toHaveValue('ST2264');
    expect(dialog.getByLabelText('Email')).toHaveValue('ann@example.org');
    expect(dialog.getByLabelText('Age')).toHaveValue('Adult');
    expect(dialog.getByLabelText('Notes')).toHaveValue('original notes');
  });

  it('discards edits on Cancel and on the Close button', async () => {
    const user = await openBird([spotlog()]);
    const dismissals = [
      () => user.click(screen.getByRole('button', { name: 'Cancel' })),
      () => user.click(screen.getByRole('button', { name: 'Close' })),
    ];

    for (const dismiss of dismissals) {
      await user.click(card('01/01/2026'));
      await user.type(screen.getByLabelText('Notes'), ' changed');
      await dismiss();

      expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    }

    await user.click(card('01/01/2026'));
    expect(screen.getByLabelText('Notes')).toHaveValue('original notes');
    expect(api.updateAdminSpotlog).not.toHaveBeenCalled();
  });

  it('ignores a backdrop click when there are unsaved edits', async () => {
    const user = await openBird([spotlog()]);

    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('dialog'));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();

    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' changed');
    await user.click(screen.getByRole('dialog'));
    expect(screen.getByLabelText('Notes')).toHaveValue('original notes changed');
  });

  it('keeps the dialog open when a press inside it is released on the backdrop', async () => {
    const user = await openBird([spotlog()]);

    await user.click(card('01/01/2026'));
    const dialog = screen.getByRole('dialog');
    await user.pointer([
      { keys: '[MouseLeft>]', target: screen.getByLabelText('Notes') },
      { target: dialog },
      { keys: '[/MouseLeft]' },
    ]);

    expect(screen.getByRole('dialog')).toBeInTheDocument();
  });

  it('ignores Escape while there are unsaved edits', async () => {
    const user = await openBird([spotlog()]);
    // jsdom does not turn the Escape key into the dialog's native cancel event.
    const pressEscape = () => {
      const event = new Event('cancel', { cancelable: true });
      fireEvent(screen.getByRole('dialog'), event);
      return event;
    };

    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' changed');
    const event = pressEscape();

    expect(event.defaultPrevented).toBe(true);
    expect(screen.getByRole('dialog')).toBeInTheDocument();
    expect(screen.getByLabelText('Notes')).toHaveValue('original notes changed');

    await user.click(screen.getByRole('button', { name: 'Cancel' }));
    await user.click(card('01/01/2026'));
    pressEscape();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('reopens the dialog if the browser force-closes it with unsaved edits', async () => {
    const user = await openBird([spotlog()]);
    const forceClose = () => {
      const dialog = screen.getByRole<HTMLDialogElement>('dialog');
      dialog.close();
      fireEvent(dialog, new Event('close'));
      return dialog;
    };

    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' changed');
    const dialog = forceClose();

    expect(dialog.open).toBe(true);
    expect(screen.getByLabelText('Notes')).toHaveValue('original notes changed');

    await user.click(screen.getByRole('button', { name: 'Cancel' }));
    await user.click(card('01/01/2026'));
    const clean = forceClose();
    expect(clean).not.toBeInTheDocument();
  });

  it('saves only the edited sighting and closes the dialog', async () => {
    const other = spotlog({ spotId: 2, sightedDateDisplay: '02/02/2026', notes: 'other notes' });
    const user = await openBird([spotlog(), other]);
    vi.mocked(api.updateAdminSpotlog).mockResolvedValue(spotlog({ notes: 'corrected notes' }));

    await user.click(card('01/01/2026'));
    const save = within(screen.getByRole('dialog')).getByRole('button', { name: 'Save' });
    expect(save).toBeDisabled();
    await user.clear(screen.getByLabelText('Notes'));
    await user.type(screen.getByLabelText('Notes'), 'corrected notes');
    await user.click(save);

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(api.updateAdminSpotlog).toHaveBeenCalledTimes(1);
    expect(api.updateAdminSpotlog).toHaveBeenCalledWith(1, expect.objectContaining({ notes: 'corrected notes' }));
    expect(api.updateAdminBird).not.toHaveBeenCalled();
    expect(cardContent('01/01/2026')).toHaveTextContent('corrected notes');
    expect(cardContent('02/02/2026')).toHaveTextContent('other notes');
  });

  it('keeps the original time of day when the date is unchanged', async () => {
    const original = spotlog({ ts: '2026-01-01T14:25:00Z', submissionTs: '2026-01-02T10:30:00Z' });
    const user = await openBird([original]);
    vi.mocked(api.updateAdminSpotlog).mockResolvedValue(original);

    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' typo fixed');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(api.updateAdminSpotlog).toHaveBeenCalledWith(
      1,
      expect.objectContaining({ ts: '2026-01-01T14:25:00Z', submissionTs: '2026-01-02T10:30:00Z' }),
    );
  });

  it('rejects an invalid coordinate without calling the API', async () => {
    const user = await openBird([spotlog()]);

    await user.click(card('01/01/2026'));
    for (const invalid of ['51,3', '']) {
      await user.clear(screen.getByLabelText('Latitude'));
      if (invalid) await user.type(screen.getByLabelText('Latitude'), invalid);
      await user.click(screen.getByRole('button', { name: 'Save' }));

      expect(within(screen.getByRole('dialog')).getByRole('alert')).toHaveTextContent(
        'Enter a valid latitude and longitude.',
      );
    }
    expect(api.updateAdminSpotlog).not.toHaveBeenCalled();
  });

  it('keeps the dialog open when the save fails', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.updateAdminSpotlog).mockRejectedValue(new Error('Server says no.'));

    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' changed');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(await within(screen.getByRole('dialog')).findByRole('alert')).toHaveTextContent('Server says no.');
    expect(screen.getByLabelText('Notes')).toHaveValue('original notes changed');
    expect(screen.getByLabelText('Notes')).toBeEnabled();
  });

  it('disables the dialog while saving', async () => {
    const user = await openBird([spotlog()]);
    const saveGate = deferred<AdminSpotlog>();
    vi.mocked(api.updateAdminSpotlog).mockReturnValue(saveGate.promise);

    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' changed');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(screen.getByLabelText('Notes')).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Saving…' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Close' })).toBeDisabled();
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }));
    expect(screen.getByRole('dialog')).toBeInTheDocument();

    saveGate.resolve(spotlog({ notes: 'original notes changed' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it("does not save sightings from the bird's Save changes", async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.updateAdminBird).mockResolvedValue(bird());

    await user.click(screen.getByRole('button', { name: 'Save changes' }));

    await screen.findByText('Saved.');
    expect(api.updateAdminSpotlog).not.toHaveBeenCalled();
  });

  it('confirms deletion mentioning the photo count', async () => {
    const user = await openBird([spotlog({ photoCount: 2 })]);

    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
    expect(screen.getByRole('dialog')).toHaveTextContent('Delete this sighting and its 2 photos?');

    await user.click(screen.getByRole('button', { name: 'Keep sighting' }));
    expect(screen.getByRole('button', { name: 'Delete sighting' })).toBeInTheDocument();
    expect(api.deleteAdminSpotlog).not.toHaveBeenCalled();
  });

  it('removes the card after deleting', async () => {
    const user = await openBird([spotlog(), spotlog({ spotId: 2, sightedDateDisplay: '02/02/2026' })]);
    const deleteGate = deferred<void>();
    vi.mocked(api.deleteAdminSpotlog).mockReturnValue(deleteGate.promise);

    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
    await user.click(screen.getByRole('button', { name: 'Confirm delete' }));

    expect(api.deleteAdminSpotlog).toHaveBeenCalledWith(1);
    expect(screen.getByRole('button', { name: 'Deleting…' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Close' })).toBeDisabled();
    expect(screen.getByLabelText('Notes')).toBeDisabled();

    deleteGate.resolve();
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(screen.queryByRole('button', { name: 'Edit sighting of 01/01/2026' })).not.toBeInTheDocument();
    expect(card('02/02/2026')).toBeInTheDocument();
  });

  it('shows the error when deletion fails', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.deleteAdminSpotlog).mockRejectedValue(new Error('Cannot delete that.'));

    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
    expect(screen.getByRole('dialog')).toHaveTextContent('Delete this sighting?');
    await user.click(screen.getByRole('button', { name: 'Confirm delete' }));

    expect(await within(screen.getByRole('dialog')).findByRole('alert')).toHaveTextContent('Cannot delete that.');
    expect(card('01/01/2026')).toBeInTheDocument();
  });

  it('refreshes the bird status after a sighting is saved or deleted', async () => {
    const user = await openBird([spotlog()]);
    const dead = bird({ alive: false });
    const refreshGate = deferred<AdminBird>();
    vi.mocked(api.getAdminBird).mockReturnValueOnce(refreshGate.promise).mockResolvedValue(bird());
    vi.mocked(api.updateAdminSpotlog).mockResolvedValue(spotlog({ isAlive: false }));
    vi.mocked(api.deleteAdminSpotlog).mockResolvedValue();
    vi.mocked(api.updateAdminBird).mockResolvedValue(dead);

    await user.click(card('01/01/2026'));
    await user.selectOptions(screen.getByLabelText('Status'), 'dead');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    // Saving the bird before its status is refreshed would send the stale value as an override.
    await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeDisabled());
    expect(api.getAdminBird).toHaveBeenLastCalledWith('GBT00001');
    // The refresh reads this bird exactly, not through the substring search, which could miss it.
    expect(api.searchAdminBirds).toHaveBeenCalledTimes(1);
    refreshGate.resolve(dead);
    await screen.findByDisplayValue('Dead');
    expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled();

    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
    await user.click(screen.getByRole('button', { name: 'Confirm delete' }));
    await screen.findByDisplayValue('Alive');

    await user.click(screen.getByRole('button', { name: 'Save changes' }));
    expect(api.updateAdminBird).toHaveBeenCalledWith('GBT00001', expect.objectContaining({ alive: true }));
  });

  it('keeps a pending status edit during that refresh', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.deleteAdminSpotlog).mockResolvedValue();

    await user.selectOptions(screen.getByDisplayValue('Alive'), 'dead');
    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
    await user.click(screen.getByRole('button', { name: 'Confirm delete' }));

    await waitFor(() => expect(api.getAdminBird).toHaveBeenCalledTimes(1));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());
    expect(screen.getByDisplayValue('Dead')).toBeInTheDocument();
  });

  it('applies a later status refresh started before an earlier one landed', async () => {
    const user = await openBird([spotlog(), spotlog({ spotId: 2, sightedDateDisplay: '02/02/2026', notes: 'second notes' })]);
    const firstRefresh = deferred<AdminBird>();
    const secondSave = deferred<AdminSpotlog>();
    vi.mocked(api.getAdminBird)
      .mockReturnValueOnce(firstRefresh.promise)
      .mockResolvedValueOnce(bird({ alive: true }));
    vi.mocked(api.updateAdminSpotlog)
      .mockResolvedValueOnce(spotlog({ notes: 'first edit' }))
      .mockReturnValueOnce(secondSave.promise);
    vi.mocked(api.updateAdminBird).mockResolvedValue(bird());

    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' edit');
    await user.click(screen.getByRole('button', { name: 'Save' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(api.getAdminBird).toHaveBeenCalledTimes(1);

    // The second save starts while the first refresh is still pending.
    await user.click(card('02/02/2026'));
    await user.type(screen.getByLabelText('Notes'), ' edit');
    await user.click(screen.getByRole('button', { name: 'Save' }));
    expect(api.updateAdminSpotlog).toHaveBeenCalledTimes(2);

    firstRefresh.resolve(bird({ alive: false }));
    await screen.findByDisplayValue('Dead');

    secondSave.resolve(spotlog({ spotId: 2, sightedDateDisplay: '02/02/2026', notes: 'second notes edit' }));
    await waitFor(() => expect(api.getAdminBird).toHaveBeenCalledTimes(2));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());
    expect(screen.getByDisplayValue('Alive')).toBeInTheDocument();
    expect(screen.queryByDisplayValue('Dead')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Save changes' }));
    expect(api.updateAdminBird).toHaveBeenCalledWith('GBT00001', expect.objectContaining({ alive: true }));
  });

  it('keeps a status chosen by hand through later refreshes, even when one matches it', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.getAdminBird)
      .mockResolvedValueOnce(bird({ alive: false }))
      .mockResolvedValueOnce(bird({ alive: true }));
    vi.mocked(api.updateAdminSpotlog).mockResolvedValue(spotlog());
    vi.mocked(api.updateAdminBird).mockResolvedValue(bird({ alive: false, aliveManualOverride: true }));

    await user.selectOptions(screen.getByDisplayValue('Alive'), 'dead');
    for (const refreshes of [1, 2]) {
      await user.click(card('01/01/2026'));
      await user.type(screen.getByLabelText('Notes'), ' changed');
      await user.click(screen.getByRole('button', { name: 'Save' }));
      await waitFor(() => expect(api.getAdminBird).toHaveBeenCalledTimes(refreshes));
      await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());
    }

    expect(screen.getByDisplayValue('Dead')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Save changes' }));
    expect(api.updateAdminBird).toHaveBeenCalledWith('GBT00001', expect.objectContaining({ alive: false }));
  });

  it('follows refreshes again when a chosen status is changed back', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.getAdminBird).mockResolvedValue(bird({ alive: false }));
    vi.mocked(api.updateAdminSpotlog).mockResolvedValue(spotlog());
    vi.mocked(api.updateAdminBird).mockResolvedValue(bird({ alive: false }));

    await user.selectOptions(screen.getByDisplayValue('Alive'), 'dead');
    await user.selectOptions(screen.getByDisplayValue('Dead'), 'alive');
    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' changed');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    // The dialog has a status of its own, so wait for it to close before reading the bird's.
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(await screen.findByDisplayValue('Dead')).toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());
    await user.click(screen.getByRole('button', { name: 'Save changes' }));
    expect(api.updateAdminBird).toHaveBeenCalledWith('GBT00001', expect.objectContaining({ alive: false }));
  });

  it('treats a refreshed status as the stored one when a choice is changed back', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.getAdminBird)
      .mockResolvedValueOnce(bird({ alive: false }))
      .mockResolvedValueOnce(bird({ alive: true }));
    vi.mocked(api.updateAdminSpotlog).mockResolvedValue(spotlog());
    vi.mocked(api.updateAdminBird).mockResolvedValue(bird());
    const editSighting = async (refreshes: number) => {
      await user.click(card('01/01/2026'));
      await user.type(screen.getByLabelText('Notes'), ' changed');
      await user.click(screen.getByRole('button', { name: 'Save' }));
      await waitFor(() => expect(api.getAdminBird).toHaveBeenCalledTimes(refreshes));
      await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());
    };

    await user.selectOptions(screen.getByDisplayValue('Alive'), 'dead');
    await editSighting(1);
    // The stored status is now Dead, so picking Alive and then Dead again ends on the stored value.
    await user.selectOptions(screen.getByDisplayValue('Dead'), 'alive');
    await user.selectOptions(screen.getByDisplayValue('Alive'), 'dead');
    await editSighting(2);

    expect(screen.getByDisplayValue('Alive')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Save changes' }));
    expect(api.updateAdminBird).toHaveBeenCalledWith('GBT00001', expect.objectContaining({ alive: true }));
  });

  it('follows refreshes again once a chosen status is saved', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.updateAdminBird).mockResolvedValue(bird({ alive: false, aliveManualOverride: true }));
    vi.mocked(api.updateAdminSpotlog).mockResolvedValue(spotlog());

    await user.selectOptions(screen.getByDisplayValue('Alive'), 'dead');
    await user.click(screen.getByRole('button', { name: 'Save changes' }));
    await screen.findByText('Saved.');

    vi.mocked(api.getAdminBird).mockResolvedValue(bird({ alive: true }));
    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' changed');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    // The dialog has a status of its own, so wait for it to close before reading the bird's.
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(await screen.findByDisplayValue('Alive')).toBeInTheDocument();
  });

  it('disables Reset to automatic while the status is refreshing', async () => {
    const user = await openBird([spotlog()], bird({ aliveManualOverride: true }));
    const refreshGate = deferred<AdminBird>();
    vi.mocked(api.getAdminBird).mockReturnValueOnce(refreshGate.promise);
    vi.mocked(api.updateAdminSpotlog).mockResolvedValue(spotlog());

    await user.click(card('01/01/2026'));
    await user.type(screen.getByLabelText('Notes'), ' changed');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    await waitFor(() => expect(screen.getByRole('button', { name: 'Reset to automatic' })).toBeDisabled());
    refreshGate.resolve(bird({ aliveManualOverride: true }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Reset to automatic' })).toBeEnabled());
  });

  it('disables the sighting cards while resetting to automatic', async () => {
    const user = await openBird([spotlog()], bird({ aliveManualOverride: true }));
    const resetGate = deferred<AdminBird>();
    vi.mocked(api.clearBirdAliveOverride).mockReturnValue(resetGate.promise);

    await user.click(screen.getByRole('button', { name: 'Reset to automatic' }));

    expect(card('01/01/2026')).toBeDisabled();
    await user.click(card('01/01/2026'));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();

    resetGate.resolve(bird());
    await waitFor(() => expect(card('01/01/2026')).toBeEnabled());
  });

  it('a successful reset clears a failed status refresh and cannot be overlapped by Try again', async () => {
    const user = await openBird([spotlog()], bird({ aliveManualOverride: true }));
    vi.mocked(api.getAdminBird).mockRejectedValueOnce(new Error('offline'));
    vi.mocked(api.deleteAdminSpotlog).mockResolvedValue();
    const resetGate = deferred<AdminBird>();
    vi.mocked(api.clearBirdAliveOverride).mockReturnValue(resetGate.promise);

    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
    await user.click(screen.getByRole('button', { name: 'Confirm delete' }));
    await screen.findByText(/status could not be refreshed/);

    await user.click(screen.getByRole('button', { name: 'Reset to automatic' }));
    expect(screen.getByRole('button', { name: 'Try again' })).toBeDisabled();

    resetGate.resolve(bird({ alive: false }));
    await waitFor(() => expect(screen.queryByText(/status could not be refreshed/)).not.toBeInTheDocument());
    expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled();
    expect(screen.getByDisplayValue('Dead')).toBeInTheDocument();
  });

  it('warns when the bird status cannot be refreshed', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.getAdminBird).mockRejectedValue(new Error('offline'));
    vi.mocked(api.deleteAdminSpotlog).mockResolvedValue();

    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
    await user.click(screen.getByRole('button', { name: 'Confirm delete' }));

    expect(await screen.findByText(/status could not be refreshed/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Save changes' })).toBeDisabled();
  });

  it('disables the sighting cards while the bird is saving', async () => {
    const user = await openBird([spotlog()]);
    const saveGate = deferred<AdminBird>();
    vi.mocked(api.updateAdminBird).mockReturnValue(saveGate.promise);

    await user.click(screen.getByRole('button', { name: 'Save changes' }));

    expect(card('01/01/2026')).toBeDisabled();
    await user.click(card('01/01/2026'));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();

    saveGate.resolve(bird());
    await waitFor(() => expect(card('01/01/2026')).toBeEnabled());
  });

  it('keeps the bird save blocked until a retried status refresh succeeds', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.deleteAdminSpotlog).mockResolvedValue();
    vi.mocked(api.getAdminBird)
      .mockRejectedValueOnce(new Error('offline'))
      .mockResolvedValue(bird({ alive: false }));

    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
    await user.click(screen.getByRole('button', { name: 'Confirm delete' }));

    await screen.findByText(/status could not be refreshed/);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Try again' })).toBeEnabled());
    expect(screen.getByRole('button', { name: 'Save changes' })).toBeDisabled();

    await user.click(screen.getByRole('button', { name: 'Try again' }));

    await screen.findByDisplayValue('Dead');
    await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());
    expect(screen.queryByText(/status could not be refreshed/)).not.toBeInTheDocument();
    expect(api.getAdminBird).toHaveBeenCalledTimes(2);
  });

  it('searching again clears a failed status refresh', async () => {
    const user = await openBird([spotlog()]);
    vi.mocked(api.deleteAdminSpotlog).mockResolvedValue();
    vi.mocked(api.getAdminBird).mockRejectedValueOnce(new Error('offline'));

    await user.click(card('01/01/2026'));
    await user.click(screen.getByRole('button', { name: 'Delete sighting' }));
    await user.click(screen.getByRole('button', { name: 'Confirm delete' }));
    await screen.findByText(/status could not be refreshed/);

    await user.click(screen.getByRole('button', { name: 'Search' }));

    await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());
    expect(screen.queryByText(/status could not be refreshed/)).not.toBeInTheDocument();
  });

  it('re-reads the status when a bird is picked again after a failed refresh', async () => {
    const user = await openFirstOfTwoBirds();
    vi.mocked(api.getAdminBird).mockRejectedValueOnce(new Error('offline'));
    await deleteSighting(user);
    await screen.findByText(/status could not be refreshed/);

    const rereadGate = deferred<AdminBird>();
    vi.mocked(api.getAdminBird).mockReturnValueOnce(rereadGate.promise);
    vi.mocked(api.updateAdminBird).mockResolvedValue(bird({ alive: false }));
    await user.click(resultButton('GBT00002'));
    await user.click(resultButton('GBT00001'));

    expect(screen.getByRole('button', { name: 'Save changes' })).toBeDisabled();
    rereadGate.resolve(bird({ alive: false }));
    await screen.findByDisplayValue('Dead');
    await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());

    await user.click(screen.getByRole('button', { name: 'Save changes' }));
    expect(api.updateAdminBird).toHaveBeenCalledWith('GBT00001', expect.objectContaining({ alive: false }));
  });

  it('keeps the bird save blocked when picking it again cannot re-read the status either', async () => {
    const user = await openFirstOfTwoBirds();
    vi.mocked(api.getAdminBird).mockRejectedValue(new Error('offline'));
    await deleteSighting(user);
    await screen.findByText(/status could not be refreshed/);

    await user.click(resultButton('GBT00002'));
    await user.click(resultButton('GBT00001'));

    expect(await screen.findByRole('alert')).toHaveTextContent('status could not be refreshed');
    expect(screen.getByRole('button', { name: 'Save changes' })).toBeDisabled();
  });

  it('re-reads the status when a refresh was discarded by picking another bird', async () => {
    const user = await openFirstOfTwoBirds();
    const refreshGate = deferred<AdminBird>();
    vi.mocked(api.getAdminBird)
      .mockReturnValueOnce(refreshGate.promise)
      .mockResolvedValue(bird({ alive: false }));
    await deleteSighting(user);
    await waitFor(() => expect(api.getAdminBird).toHaveBeenCalledTimes(1));

    await user.click(resultButton('GBT00002'));
    refreshGate.resolve(bird({ alive: false }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());
    await user.click(resultButton('GBT00001'));

    await waitFor(() => expect(api.getAdminBird).toHaveBeenCalledTimes(2));
    expect(api.getAdminBird).toHaveBeenLastCalledWith('GBT00001');
    expect(await screen.findByDisplayValue('Dead')).toBeInTheDocument();
  });

  it('does not hold another bird’s controls while the previous bird’s status is still refreshing', async () => {
    const user = userEvent.setup();
    const first = bird();
    const second = bird({ metalRing: 'GBT00002', colourRingCode: 'K99', aliveManualOverride: true });
    vi.mocked(api.searchAdminBirds).mockResolvedValue([first, second]);
    vi.mocked(api.listAdminSpotlogs).mockResolvedValue([spotlog()]);
    vi.mocked(api.getAdminBird).mockReturnValue(deferred<AdminBird>().promise);

    render(<AdminPage tab="data-manipulation" ringColours={[]} onToggleColour={noop} onOpenSighting={noop} />);

    await user.type(screen.getByPlaceholderText('e.g. GBT12345 or F:J64'), 'GBT');
    await user.click(screen.getByRole('button', { name: 'Search' }));
    await screen.findByText('2 birds match — pick one');
    await user.click(resultButton(first.metalRing));
    await screen.findByRole('button', { name: /^Edit sighting/ });
    await deleteSighting(user);
    expect(screen.getByRole('button', { name: 'Save changes' })).toBeDisabled();

    await user.click(resultButton(second.metalRing));

    expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled();
    expect(screen.getByRole('button', { name: 'Reset to automatic' })).toBeEnabled();
  });

  it('locks the bird selection while resetting to automatic', async () => {
    const overridden = bird({ aliveManualOverride: true });
    const user = await openFirstOfTwoBirds(overridden);
    const resetGate = deferred<AdminBird>();
    vi.mocked(api.clearBirdAliveOverride).mockReturnValue(resetGate.promise);

    await user.click(screen.getByRole('button', { name: 'Reset to automatic' }));

    expect(resultButton('GBT00002')).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Search' })).toBeDisabled();

    resetGate.resolve(bird());
    await waitFor(() => expect(resultButton('GBT00002')).toBeEnabled());
    expect(screen.getByRole('button', { name: 'Search' })).toBeEnabled();
  });

  it('re-reads the status when Reset to automatic fails', async () => {
    const user = await openBird([spotlog()], bird({ alive: true, aliveManualOverride: true }));
    vi.mocked(api.clearBirdAliveOverride).mockRejectedValue(new Error('Reset refused.'));
    vi.mocked(api.getAdminBird).mockResolvedValue(bird({ alive: false }));

    await user.click(screen.getByRole('button', { name: 'Reset to automatic' }));

    expect(await screen.findByText('Reset refused.')).toBeInTheDocument();
    expect(api.getAdminBird).toHaveBeenCalledWith('GBT00001');
    expect(await screen.findByDisplayValue('Dead')).toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole('button', { name: 'Save changes' })).toBeEnabled());
  });

  it('blocks the bird save when Reset to automatic and the re-read both fail', async () => {
    const user = await openBird([spotlog()], bird({ alive: true, aliveManualOverride: true }));
    vi.mocked(api.clearBirdAliveOverride).mockRejectedValue(new Error('Reset refused.'));
    vi.mocked(api.getAdminBird).mockRejectedValue(new Error('offline'));

    await user.click(screen.getByRole('button', { name: 'Reset to automatic' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('status could not be refreshed');
    expect(screen.getByRole('button', { name: 'Save changes' })).toBeDisabled();
  });

  it('does not re-read the status when switching birds without sighting changes', async () => {
    const user = await openFirstOfTwoBirds();

    await user.click(resultButton('GBT00002'));
    await user.click(resultButton('GBT00001'));

    expect(api.getAdminBird).not.toHaveBeenCalled();
  });
});
