import type { ComponentProps } from 'react';
import type { Mock } from 'vitest';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { RecordPage } from './RecordPage';
import type { SubmitPayload } from './RecordPage';
import { ApiError } from '../services/api';
import type { SubmitSightingBatchInput } from '../services/api';
import type { SubmittedBatch } from '../services/submitted-batch';

vi.mock('../maps', () => ({
  RecordMap: ({ locked }: { locked?: boolean }) => <div data-testid="record-map" data-locked={String(!!locked)} />,
  PinPreviewMap: ({ lat, lon }: { lat: number; lon: number }) => <div data-testid="pin-preview">{`${lat} ${lon}`}</div>,
}));

const COLOURS = ['Blue', 'Orange'];

function renderPage(
  initialValues?: ComponentProps<typeof RecordPage>['initialValues'],
  onSubmit = vi.fn().mockResolvedValue(undefined),
  onSubmitBatch = vi.fn().mockResolvedValue([]),
  onBatchSaved = vi.fn(),
) {
  return render(
    <MemoryRouter>
      <RecordPage
        onSubmit={onSubmit}
        onSubmitBatch={onSubmitBatch}
        onBatchSaved={onBatchSaved}
        colours={COLOURS}
        initialValues={initialValues}
      />
    </MemoryRouter>,
  );
}

const nameInput = () => screen.getByPlaceholderText<HTMLInputElement>('Your name');
const emailInput = () => screen.getByPlaceholderText<HTMLInputElement>('you@example.com');
const ringInput = () => screen.getByPlaceholderText<HTMLInputElement>(/e\.g\. F:J64/);
const rememberSwitch = () => screen.getByRole('switch', { name: /remember my name and email/i });

// Most tests are not about the first-use guide, so they start as someone who has seen it.
beforeEach(() => localStorage.setItem('fh.batchGuideSeen', '1'));
afterEach(() => localStorage.clear());

describe('RecordPage repeat sightings', () => {
  it('starts blank, with the remember switch off', () => {
    renderPage();
    expect(ringInput().value).toBe('');
    expect(nameInput().value).toBe('');
    expect(rememberSwitch()).toHaveAttribute('aria-checked', 'false');
  });

  it('prefills the bird and observer from a previous sighting but leaves the rest empty', () => {
    renderPage({
      ring: 'J64',
      colour: 'Orange',
      species: 'Herring Gull',
      observer: 'Ann',
      email: 'ann@example.com',
    });

    expect(ringInput().value).toBe('J64');
    expect(nameInput().value).toBe('Ann');
    expect(emailInput().value).toBe('ann@example.com');
    expect(screen.getByDisplayValue<HTMLSelectElement>('Orange').value).toBe('Orange');
    expect((document.querySelector('input[type="date"]') as HTMLInputElement).value).toBe('');
    expect(screen.getByRole('checkbox')).not.toBeChecked();
  });
});

describe('RecordPage remembered details', () => {
  it('names the remember switch by its label only', () => {
    renderPage();
    expect(
      screen.getByRole('switch', {
        name: "Remember my name and email on this device. Remembering them doesn't send them anywhere.",
      }),
    ).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Privacy' })).toHaveAttribute('href', '/privacy');
  });

  it('prefills stored details and shows the switch on', () => {
    localStorage.setItem('fh.observerDetails', JSON.stringify({ observer: 'Bob', email: 'bob@example.com' }));
    renderPage();

    expect(nameInput().value).toBe('Bob');
    expect(emailInput().value).toBe('bob@example.com');
    expect(rememberSwitch()).toHaveAttribute('aria-checked', 'true');
  });

  it('lets a carried-over sighting win over stored details', () => {
    localStorage.setItem('fh.observerDetails', JSON.stringify({ observer: 'Bob', email: 'bob@example.com' }));
    renderPage({ ring: 'J64', colour: 'Blue', species: 'Herring Gull', observer: 'Ann', email: 'ann@example.com' });

    expect(nameInput().value).toBe('Ann');
  });

  it('deletes the stored details when the switch is turned off', async () => {
    localStorage.setItem('fh.observerDetails', JSON.stringify({ observer: 'Bob', email: 'bob@example.com' }));
    renderPage();

    await userEvent.click(rememberSwitch());

    expect(rememberSwitch()).toHaveAttribute('aria-checked', 'false');
    expect(localStorage.getItem('fh.observerDetails')).toBeNull();
  });

  it('stores nothing just from turning the switch on', async () => {
    renderPage();
    await userEvent.click(rememberSwitch());
    expect(localStorage.getItem('fh.observerDetails')).toBeNull();
  });

  it('stores the name and email after a sighting is saved with the switch on', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined);
    renderPage(undefined, onSubmit);

    await userEvent.type(ringInput(), 'J64');
    await userEvent.type(document.querySelector('input[type="date"]') as HTMLInputElement, '2026-10-01');
    await userEvent.type(screen.getByPlaceholderText(/e\.g\. .*36\.7509/), '36.7509, -4.0527');
    await userEvent.click(screen.getByRole('button', { name: 'Search' }));
    await userEvent.type(nameInput(), ' Cat ');
    await userEvent.type(emailInput(), 'cat@example.com');
    await userEvent.click(rememberSwitch());
    await userEvent.click(screen.getByRole('button', { name: 'Save sighting' }));

    expect(onSubmit).toHaveBeenCalledTimes(1);
    expect(JSON.parse(localStorage.getItem('fh.observerDetails') ?? 'null')).toEqual({
      observer: 'Cat',
      email: 'cat@example.com',
    });
  });

  it('stores nothing after a sighting is saved with the switch off', async () => {
    renderPage();

    await userEvent.type(ringInput(), 'J64');
    await userEvent.type(document.querySelector('input[type="date"]') as HTMLInputElement, '2026-10-01');
    await userEvent.type(screen.getByPlaceholderText(/e\.g\. .*36\.7509/), '36.7509, -4.0527');
    await userEvent.click(screen.getByRole('button', { name: 'Search' }));
    await userEvent.type(nameInput(), 'Cat');
    await userEvent.click(screen.getByRole('button', { name: 'Save sighting' }));

    expect(localStorage.getItem('fh.observerDetails')).toBeNull();
  });
});

const GUID_RE = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

const saveButton = () => screen.getByRole('button', { name: 'Save sighting' });

async function fillRequiredFields() {
  await userEvent.type(ringInput(), 'J64');
  await userEvent.type(document.querySelector('input[type="date"]') as HTMLInputElement, '2026-10-01');
  await userEvent.type(screen.getByPlaceholderText(/e\.g\. .*36\.7509/), '36.7509, -4.0527');
  await userEvent.click(screen.getByRole('button', { name: 'Search' }));
}

const sentId = (onSubmit: ReturnType<typeof vi.fn>, call: number): string | undefined =>
  (onSubmit.mock.calls[call][0] as SubmitPayload).submissionId;

describe('RecordPage submission id', () => {
  // Restored by hand: vi.unstubAllGlobals() would also remove the localStorage stub that
  // vitest.setup.ts installs.
  const realCrypto = globalThis.crypto;
  afterEach(() => vi.stubGlobal('crypto', realCrypto));

  it('sends a submission id with the sighting', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined);
    renderPage(undefined, onSubmit);

    await fillRequiredFields();
    await userEvent.click(saveButton());

    expect(sentId(onSubmit, 0)).toMatch(GUID_RE);
  });

  it('reuses the submission id when retrying after a failure', async () => {
    const onSubmit = vi.fn().mockRejectedValueOnce(new Error('Failed to fetch')).mockResolvedValue(undefined);
    renderPage(undefined, onSubmit);

    await fillRequiredFields();
    await userEvent.click(saveButton());
    await userEvent.click(saveButton());

    expect(sentId(onSubmit, 0)).toMatch(GUID_RE);
    expect(sentId(onSubmit, 1)).toBe(sentId(onSubmit, 0));
  });

  it('keeps the submission id when the details are edited before retrying', async () => {
    const onSubmit = vi.fn().mockRejectedValueOnce(new Error('Failed to fetch')).mockResolvedValue(undefined);
    renderPage(undefined, onSubmit);

    await fillRequiredFields();
    await userEvent.click(saveButton());
    await userEvent.type(nameInput(), 'Ann');
    await userEvent.click(saveButton());

    expect(sentId(onSubmit, 0)).toMatch(GUID_RE);
    expect(sentId(onSubmit, 1)).toBe(sentId(onSubmit, 0));
  });

  it('uses a new submission id after a successful save', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined);
    renderPage(undefined, onSubmit);

    await fillRequiredFields();
    await userEvent.click(saveButton());
    await fillRequiredFields();
    await userEvent.click(saveButton());

    expect(sentId(onSubmit, 1)).toMatch(GUID_RE);
    expect(sentId(onSubmit, 1)).not.toBe(sentId(onSubmit, 0));
  });

  it('submits without an id when randomUUID is unavailable', async () => {
    vi.stubGlobal('crypto', {});
    const onSubmit = vi.fn().mockResolvedValue(undefined);
    renderPage(undefined, onSubmit);

    await fillRequiredFields();
    await userEvent.click(saveButton());

    expect(onSubmit).toHaveBeenCalledTimes(1);
    expect(sentId(onSubmit, 0)).toBeUndefined();
  });
});

const singleTab = () => screen.getByRole('tab', { name: 'One gull' });
const severalTab = () => screen.getByRole('tab', { name: 'Several gulls' });
const gull = (n: number) => within(screen.getByRole('group', { name: `Gull ${n}` }));
const gulls = () => screen.queryAllByRole('group', { name: /^Gull \d+$/ });
const gullRing = (n: number) => gull(n).getByPlaceholderText<HTMLInputElement>(/e\.g\. F:J64/);
const addGull = () => screen.getByRole('button', { name: 'Add another gull' });
const dateInput = () => document.querySelector('input[type="date"]') as HTMLInputElement;

async function fillSharedFields() {
  await userEvent.type(dateInput(), '2026-10-01');
  await userEvent.type(screen.getByPlaceholderText(/e\.g\. .*36\.7509/), '36.7509, -4.0527');
  await userEvent.click(screen.getByRole('button', { name: 'Search' }));
}

describe('RecordPage several gulls', () => {
  // jsdom implements neither method, and the photo thumbnails use both.
  beforeEach(() => {
    Object.assign(URL, { createObjectURL: () => 'blob:photo', revokeObjectURL: () => {} });
  });
  afterEach(() => {
    Reflect.deleteProperty(URL, 'createObjectURL');
    Reflect.deleteProperty(URL, 'revokeObjectURL');
  });

  it('shows the single gull tab by default', () => {
    renderPage();

    expect(singleTab()).toHaveAttribute('aria-selected', 'true');
    expect(severalTab()).toHaveAttribute('aria-selected', 'false');
    expect(gulls()).toHaveLength(0);
    expect(saveButton()).toBeInTheDocument();
  });

  it('keeps details when switching tabs', async () => {
    renderPage();
    await fillRequiredFields();
    await userEvent.type(nameInput(), 'Ann');

    await userEvent.click(severalTab());

    expect(gulls()).toHaveLength(2);
    expect(gullRing(1).value).toBe('J64');
    expect(gullRing(2).value).toBe('');
    expect(nameInput().value).toBe('Ann');
    expect(dateInput().value).toBe('2026-10-01');

    await userEvent.click(singleTab());

    expect(ringInput().value).toBe('J64');
    expect(nameInput().value).toBe('Ann');
  });

  it('moves between the tabs with the arrow keys', async () => {
    renderPage();
    singleTab().focus();

    await userEvent.keyboard('{ArrowRight}');
    expect(severalTab()).toHaveFocus();
    expect(severalTab()).toHaveAttribute('aria-selected', 'true');

    await userEvent.keyboard('{ArrowLeft}');
    expect(singleTab()).toHaveAttribute('aria-selected', 'true');
  });

  it('adds and removes gulls up to 50', async () => {
    renderPage();
    await userEvent.click(severalTab());
    await userEvent.type(gullRing(2), 'J65');

    await userEvent.click(screen.getByRole('button', { name: 'Remove gull 1' }));

    expect(gulls()).toHaveLength(1);
    expect(gullRing(1).value).toBe('J65');
    expect(screen.queryByRole('button', { name: 'Remove gull 1' })).not.toBeInTheDocument();

    const add = addGull();
    for (let count = 1; count < 50; count++) fireEvent.click(add);

    expect(gulls()).toHaveLength(50);
    expect(add).toBeDisabled();
  });

  it('shows validation errors on each gull and sends nothing', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined);
    renderPage(undefined, onSubmit);
    await userEvent.click(severalTab());
    await userEvent.click(addGull());
    await fillSharedFields();
    await userEvent.type(gullRing(1), 'J64');
    await userEvent.type(gullRing(3), 'F:J64');

    await userEvent.click(screen.getByRole('button', { name: 'Save 3 gulls' }));

    expect(gull(2).getByText('Please enter the ring code.')).toBeInTheDocument();
    expect(gull(3).getByText('This ring and colour are already in the list.')).toBeInTheDocument();
    expect(gull(1).queryByText(/Please/)).not.toBeInTheDocument();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('treats a ring with another scheme prefix as a different ring', async () => {
    renderPage();
    await userEvent.click(severalTab());
    await fillSharedFields();
    await userEvent.type(gullRing(1), 'J64');
    await userEvent.type(gullRing(2), 'X:J64');

    await userEvent.click(screen.getByRole('button', { name: 'Save 2 gulls' }));

    expect(screen.queryByText('This ring and colour are already in the list.')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^Confirm and save/ })).toBeInTheDocument();
  });

  it('keeps photos with their own gull', async () => {
    renderPage();
    await userEvent.click(severalTab());

    await userEvent.upload(
      gull(2).getByLabelText(/Add photos/),
      new File(['x'], 'second.jpg', { type: 'image/jpeg' }),
    );

    expect(await gull(2).findByRole('button', { name: 'Remove photo' })).toBeInTheDocument();
    expect(gull(1).queryByRole('button', { name: 'Remove photo' })).not.toBeInTheDocument();
  });

  it('blocks a batch over 100 MB', async () => {
    renderPage();
    await userEvent.click(severalTab());
    for (let count = 2; count < 5; count++) await userEvent.click(addGull());
    await fillSharedFields();
    // A real 5 MB file per photo would only slow the test down.
    const photo = (name: string) => {
      const file = new File(['x'], name, { type: 'image/jpeg' });
      Object.defineProperty(file, 'size', { value: 5 * 1024 * 1024 });
      return file;
    };
    for (let n = 1; n <= 5; n++) {
      await userEvent.type(gullRing(n), `J6${n}`);
      await userEvent.upload(
        gull(n).getByLabelText(/Add photos/),
        [1, 2, 3, 4, 5].map((i) => photo(`${n}-${i}.jpg`)),
      );
      await gull(n).findByText('5 of 5 photos added');
    }

    await userEvent.click(screen.getByRole('button', { name: 'Save 5 gulls' }));

    expect(
      screen.getByText('The photos in one batch must total 100 MB or less. Remove some photos and try again.'),
    ).toBeInTheDocument();
  });
});

describe('RecordPage saving several gulls', () => {
  const saved = (index: number) => ({ index, saved: true, spotId: index + 1, publicId: `bird-${index}` });
  const failed = (index: number, code: string, message: string) => ({ index, saved: false, code, message });
  const unknownRing = 'No Blue ring with code J65 was found. Check the code and the ring colour.';
  const saveBoth = () => screen.getByRole('button', { name: 'Save 2 gulls' });
  const confirmSave = () => userEvent.click(screen.getByRole('button', { name: /^Confirm and save/ }));
  const sendBoth = async () => {
    await userEvent.click(saveBoth());
    await confirmSave();
  };
  const sentBirds = (onSubmitBatch: Mock, call: number) =>
    (onSubmitBatch.mock.calls[call][0] as SubmitSightingBatchInput).birds;

  async function fillTwoGulls(onSubmitBatch: Mock, onBatchSaved: Mock = vi.fn()) {
    const onSubmit = vi.fn().mockResolvedValue(undefined);
    renderPage(undefined, onSubmit, onSubmitBatch, onBatchSaved);
    await userEvent.click(severalTab());
    await fillSharedFields();
    await userEvent.type(nameInput(), 'Ann');
    await userEvent.type(gullRing(1), 'J64');
    await userEvent.type(gullRing(2), 'J65');
    return onSubmit;
  }

  const serverProblem = 'This gull could not be saved because of a server problem. Please try again.';
  const card = (n: number) => screen.getByRole('group', { name: `Gull ${n}` });
  const saveOne = () => screen.getByRole('button', { name: 'Save 1 gull' });
  const sendOne = async () => {
    await userEvent.click(saveOne());
    await confirmSave();
  };
  const blockedHint = 'Correct or remove the gulls in red to save again.';
  /** Gull 1 is saved and gull 2 has a ring nobody knows. */
  const oneSavedOneFailed = () => vi.fn().mockResolvedValueOnce([saved(0), failed(1, 'colour_ring_not_found', unknownRing)]);

  it('keeps saved gulls in place as compact green cards', async () => {
    await fillTwoGulls(oneSavedOneFailed());

    await sendBoth();

    expect(gulls()).toHaveLength(2);
    expect(card(1)).toHaveAttribute('data-state', 'saved');
    expect(gull(1).getByText('Saved')).toBeInTheDocument();
    expect(gull(1).getByText('Blue J64')).toBeInTheDocument();
    expect(gull(1).queryByRole('textbox')).not.toBeInTheDocument();
    expect(gull(1).queryByRole('button')).not.toBeInTheDocument();
    const link = gull(1).getByRole('link', { name: /Blue J64/ });
    expect(link).toHaveAttribute('href', '/bird/bird-0');
    expect(link).toHaveAttribute('target', '_blank');
  });

  it('marks failed gulls in red and blocks saving', async () => {
    await fillTwoGulls(oneSavedOneFailed());

    await sendBoth();

    expect(card(2)).toHaveAttribute('data-state', 'failed');
    expect(gull(2).getByText('Not saved')).toBeInTheDocument();
    expect(gull(2).getByRole('alert')).toHaveTextContent(unknownRing);
    expect(saveOne()).toBeDisabled();
    expect(saveOne()).toHaveAccessibleDescription(blockedHint);
  });

  it('unblocks saving once a failed gull is edited', async () => {
    await fillTwoGulls(oneSavedOneFailed());
    await sendBoth();

    await userEvent.type(gullRing(2), '{Backspace}6');

    expect(card(2)).not.toHaveAttribute('data-state');
    expect(gull(2).queryByRole('alert')).not.toBeInTheDocument();
    expect(saveOne()).toBeEnabled();
    expect(screen.queryByText(blockedHint)).not.toBeInTheDocument();
  });

  it('unblocks saving once a failed gull is removed', async () => {
    const onSubmitBatch = vi
      .fn()
      .mockResolvedValueOnce([saved(0), failed(1, 'colour_ring_not_found', unknownRing), failed(2, 'unexpected_error', serverProblem)]);
    await fillTwoGulls(onSubmitBatch);
    await userEvent.click(addGull());
    await userEvent.type(gullRing(3), 'J66');
    await userEvent.click(screen.getByRole('button', { name: 'Save 3 gulls' }));
    await confirmSave();
    expect(screen.getByRole('button', { name: 'Save 2 gulls' })).toBeDisabled();

    await userEvent.click(screen.getByRole('button', { name: 'Remove gull 2' }));

    expect(saveOne()).toBeEnabled();
  });

  it('does not block saving after a server error', async () => {
    await fillTwoGulls(vi.fn().mockResolvedValue([saved(0), failed(1, 'unexpected_error', serverProblem)]));

    await sendBoth();

    expect(card(2)).toHaveAttribute('data-state', 'failed');
    expect(gull(2).getByRole('alert')).toHaveTextContent(serverProblem);
    expect(saveOne()).toBeEnabled();
  });

  it('marks gulls with form errors in red', async () => {
    await fillTwoGulls(vi.fn());
    await userEvent.clear(gullRing(2));

    await userEvent.click(saveBoth());

    expect(card(2)).toHaveAttribute('data-state', 'failed');
    expect(card(1)).not.toHaveAttribute('data-state');
  });

  it('locks the shared details and tabs while saved gulls wait', async () => {
    await fillTwoGulls(oneSavedOneFailed());
    await userEvent.type(emailInput(), 'ann@example.com');
    expect(screen.getByTestId('record-map')).toHaveAttribute('data-locked', 'false');

    await sendBoth();

    expect(dateInput()).toBeDisabled();
    expect(nameInput()).toBeDisabled();
    expect(emailInput()).toBeDisabled();
    expect(screen.getByRole('checkbox')).toBeDisabled();
    expect(screen.getByPlaceholderText(/e\.g\. .*36\.7509/)).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Search' })).toBeDisabled();
    expect(screen.getByTestId('record-map')).toHaveAttribute('data-locked', 'true');
    expect(singleTab()).toBeDisabled();
    expect(severalTab()).toBeDisabled();
    expect(addGull()).toBeEnabled();
  });

  it('locks the map and coordinates while the batch is being saved', async () => {
    let answer: (results: ReturnType<typeof failed>[]) => void = () => {};
    const pending = new Promise<ReturnType<typeof failed>[]>((resolve) => {
      answer = resolve;
    });
    await fillTwoGulls(vi.fn().mockReturnValue(pending));

    await sendBoth();

    expect(screen.getByPlaceholderText(/e\.g\. .*36\.7509/)).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Search' })).toBeDisabled();
    expect(screen.getByTestId('record-map')).toHaveAttribute('data-locked', 'true');

    answer([failed(0, 'colour_ring_not_found', unknownRing), failed(1, 'colour_ring_not_found', unknownRing)]);

    await waitFor(() => expect(screen.getByTestId('record-map')).toHaveAttribute('data-locked', 'false'));
    expect(screen.getByRole('button', { name: 'Search' })).toBeEnabled();
  });

  it('unblocks every gull when a shared detail is corrected and none was saved', async () => {
    const badDate = 'The date cannot be in the future.';
    await fillTwoGulls(
      vi.fn().mockResolvedValue([failed(0, 'validation_failed', badDate), failed(1, 'validation_failed', badDate)]),
    );
    await sendBoth();
    expect(saveBoth()).toBeDisabled();
    expect(dateInput()).toBeEnabled();

    fireEvent.change(dateInput(), { target: { value: '2026-09-30' } });

    expect(saveBoth()).toBeEnabled();
    expect(card(1)).not.toHaveAttribute('data-state');
    expect(card(2)).not.toHaveAttribute('data-state');
  });

  it('resends only failed gulls with the same id', async () => {
    const onSubmitBatch = oneSavedOneFailed().mockResolvedValue([failed(0, 'colour_ring_not_found', unknownRing)]);
    await fillTwoGulls(onSubmitBatch);
    await sendBoth();
    await userEvent.type(gullRing(2), '{Backspace}6');

    await userEvent.click(saveOne());
    const summary = within(screen.getByRole('dialog', { name: 'Check your sightings' }));
    expect(summary.getAllByRole('listitem')).toHaveLength(1);
    expect(summary.getByRole('listitem', { name: 'Gull 2' })).toBeInTheDocument();
    await confirmSave();

    const retried = sentBirds(onSubmitBatch, 1);
    expect(retried).toHaveLength(1);
    expect(retried[0].ring).toBe('J66');
    expect(retried[0].submissionId).toMatch(GUID_RE);
    expect(retried[0].submissionId).toBe(sentBirds(onSubmitBatch, 0)[1].submissionId);
    expect(card(1)).toHaveAttribute('data-state', 'saved');
    expect(card(2)).toHaveAttribute('data-state', 'failed');
  });

  it('flags a ring that repeats a gull already saved', async () => {
    const onSubmitBatch = vi.fn().mockResolvedValue([failed(0, 'colour_ring_not_found', unknownRing), saved(1)]);
    await fillTwoGulls(onSubmitBatch);
    await sendBoth();
    await userEvent.type(gullRing(1), '{Backspace}5');

    await userEvent.click(saveOne());

    expect(gull(1).getByText('This ring and colour are already in the list.')).toBeInTheDocument();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(onSubmitBatch).toHaveBeenCalledTimes(1);
  });

  it('offers to save a gull as new when its key was reused', async () => {
    const onSubmitBatch = vi
      .fn()
      .mockResolvedValueOnce([
        saved(0),
        failed(1, 'idempotency_key_reused', 'This gull was already saved with different details.'),
      ])
      .mockResolvedValue([saved(0)]);
    await fillTwoGulls(onSubmitBatch);
    await sendBoth();

    await userEvent.click(gull(2).getByRole('button', { name: 'Save as a new sighting' }));
    await sendOne();

    expect(sentBirds(onSubmitBatch, 1)[0].submissionId).toMatch(GUID_RE);
    expect(sentBirds(onSubmitBatch, 1)[0].submissionId).not.toBe(sentBirds(onSubmitBatch, 0)[1].submissionId);
  });

  it.each([
    ['the sighting limit', new ApiError('You can submit up to 100 gulls per minute. Please wait a minute and try again.', 429, {}, 'rate_limited'), /Please wait a minute/],
    ['the request limit', new ApiError('Request failed (429).', 429), 'Too many attempts. Please wait a minute and try again.'],
  ])('keeps every gull and asks to wait on a 429 from %s', async (_limit, error, message) => {
    const onSubmitBatch = vi.fn().mockRejectedValueOnce(error).mockResolvedValue([saved(0), saved(1)]);
    await fillTwoGulls(onSubmitBatch);

    await sendBoth();

    expect(screen.getByText(message)).toBeInTheDocument();
    expect(gulls()).toHaveLength(2);
    expect(gullRing(2).value).toBe('J65');
    expect(dateInput()).toBeEnabled();
    expect(screen.getByTestId('record-map')).toHaveAttribute('data-locked', 'false');
    expect(screen.queryByRole('button', { name: 'Edit details anyway' })).not.toBeInTheDocument();

    await sendBoth();

    expect(sentBirds(onSubmitBatch, 1).map((b) => b.submissionId)).toEqual(
      sentBirds(onSubmitBatch, 0).map((b) => b.submissionId),
    );
  });

  const coordsInput = () => screen.getByPlaceholderText(/e\.g\. .*36\.7509/);
  const searchButton = () => screen.getByRole('button', { name: 'Search' });
  const editAnyway = () => screen.queryByRole('button', { name: 'Edit details anyway' });
  const bothRejected = () => [
    failed(0, 'colour_ring_not_found', unknownRing),
    failed(1, 'colour_ring_not_found', unknownRing),
  ];

  it.each([
    ['a network error', new TypeError('Failed to fetch')],
    ['an unreadable answer', new SyntaxError('Unexpected token')],
    ['a server error', new ApiError('Request failed (502).', 502)],
  ])('locks the shared details after %s until a retry is answered', async (_outcome, error) => {
    const onSubmitBatch = vi.fn().mockRejectedValueOnce(error).mockResolvedValue(bothRejected());
    await fillTwoGulls(onSubmitBatch);
    await userEvent.type(emailInput(), 'ann@example.com');

    await sendBoth();

    expect(dateInput()).toBeDisabled();
    expect(nameInput()).toBeDisabled();
    expect(emailInput()).toBeDisabled();
    expect(screen.getByRole('checkbox')).toBeDisabled();
    expect(coordsInput()).toBeDisabled();
    expect(searchButton()).toBeDisabled();
    expect(screen.getByTestId('record-map')).toHaveAttribute('data-locked', 'true');
    expect(singleTab()).toBeDisabled();
    expect(severalTab()).toBeDisabled();
    expect(gullRing(2)).toBeEnabled();
    expect(editAnyway()).toBeInTheDocument();

    await sendBoth();

    expect(dateInput()).toBeEnabled();
    expect(searchButton()).toBeEnabled();
    expect(screen.getByTestId('record-map')).toHaveAttribute('data-locked', 'false');
    expect(editAnyway()).not.toBeInTheDocument();
    expect(sentBirds(onSubmitBatch, 1).map((b) => b.submissionId)).toEqual(
      sentBirds(onSubmitBatch, 0).map((b) => b.submissionId),
    );
  });

  it('unlocks the shared details when asked to edit them anyway', async () => {
    const onSubmitBatch = vi
      .fn()
      .mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockResolvedValue(bothRejected());
    await fillTwoGulls(onSubmitBatch);
    await sendBoth();

    await userEvent.click(screen.getByRole('button', { name: 'Edit details anyway' }));

    expect(dateInput()).toBeEnabled();
    expect(nameInput()).toBeEnabled();
    expect(searchButton()).toBeEnabled();
    expect(singleTab()).toBeEnabled();
    expect(severalTab()).toBeEnabled();
    expect(screen.getByTestId('record-map')).toHaveAttribute('data-locked', 'false');
    expect(editAnyway()).not.toBeInTheDocument();

    await sendBoth();

    expect(sentBirds(onSubmitBatch, 1).map((b) => b.submissionId)).toEqual(
      sentBirds(onSubmitBatch, 0).map((b) => b.submissionId),
    );
  });

  it('keeps the lock when a retry after a lost answer hits the request limit', async () => {
    const onSubmitBatch = vi
      .fn()
      .mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockRejectedValueOnce(new ApiError('Request failed (429).', 429));
    await fillTwoGulls(onSubmitBatch);
    await sendBoth();

    await sendBoth();

    expect(onSubmitBatch).toHaveBeenCalledTimes(2);
    expect(dateInput()).toBeDisabled();
    expect(editAnyway()).toBeInTheDocument();
  });

  it('does not lock the shared details after a rejected batch', async () => {
    await fillTwoGulls(vi.fn().mockRejectedValueOnce(new ApiError('The date cannot be in the future.', 400)));

    await sendBoth();

    expect(dateInput()).toBeEnabled();
    expect(screen.getByTestId('record-map')).toHaveAttribute('data-locked', 'false');
    expect(editAnyway()).not.toBeInTheDocument();
  });

  const handedOver = (onBatchSaved: Mock) => onBatchSaved.mock.calls[0][0] as SubmittedBatch;
  const results = (onBatchSaved: Mock) =>
    handedOver(onBatchSaved).birds.map((b) => [b.ring, b.saved.publicId, b.saved.spotId]);

  it('hands the whole group over when every gull is saved', async () => {
    const onBatchSaved = vi.fn();
    const onSubmitBatch = vi.fn().mockResolvedValue([saved(0), saved(1)]);
    const onSubmit = await fillTwoGulls(onSubmitBatch, onBatchSaved);
    await userEvent.click(rememberSwitch());

    await sendBoth();

    expect(onSubmit).not.toHaveBeenCalled();
    expect(onSubmitBatch.mock.calls[0][0]).toMatchObject({
      date: '2026-10-01',
      lat: 36.7509,
      lon: -4.0527,
      observer: 'Ann',
    });
    expect(sentBirds(onSubmitBatch, 0).map((b) => b.ring)).toEqual(['J64', 'J65']);
    expect(onBatchSaved).toHaveBeenCalledTimes(1);
    expect(handedOver(onBatchSaved)).toMatchObject({
      date: '2026-10-01',
      lat: 36.7509,
      lon: -4.0527,
      observer: 'Ann',
      email: '',
      notifyOnFutureSightings: false,
    });
    expect(results(onBatchSaved)).toEqual([
      ['J64', 'bird-0', 1],
      ['J65', 'bird-1', 2],
    ]);
    expect(JSON.parse(localStorage.getItem('fh.observerDetails') ?? 'null')).toEqual({ observer: 'Ann', email: '' });
  });

  it('includes gulls saved earlier after a successful retry', async () => {
    const onBatchSaved = vi.fn();
    const onSubmitBatch = oneSavedOneFailed().mockResolvedValue([{ ...saved(0), spotId: 9, publicId: 'bird-retried' }]);
    await fillTwoGulls(onSubmitBatch, onBatchSaved);
    await sendBoth();
    await userEvent.type(gullRing(2), '{Backspace}6');

    await sendOne();

    expect(onBatchSaved).toHaveBeenCalledTimes(1);
    expect(results(onBatchSaved)).toEqual([
      ['J64', 'bird-0', 1],
      ['J66', 'bird-retried', 9],
    ]);
  });

  it('hands over the saved gulls when the last failed one is removed', async () => {
    const onBatchSaved = vi.fn();
    await fillTwoGulls(oneSavedOneFailed(), onBatchSaved);
    await sendBoth();

    await userEvent.click(screen.getByRole('button', { name: 'Remove gull 2' }));

    expect(onBatchSaved).toHaveBeenCalledTimes(1);
    expect(results(onBatchSaved)).toEqual([['J64', 'bird-0', 1]]);
  });

  it('stays on the form while any gull is pending', async () => {
    const onBatchSaved = vi.fn();
    await fillTwoGulls(oneSavedOneFailed(), onBatchSaved);
    await userEvent.click(addGull());
    await userEvent.type(gullRing(3), 'J66');
    await userEvent.click(screen.getByRole('button', { name: 'Save 3 gulls' }));
    await confirmSave();

    await userEvent.click(screen.getByRole('button', { name: 'Remove gull 2' }));

    expect(onBatchSaved).not.toHaveBeenCalled();
    expect(gulls()).toHaveLength(2);
  });
});

describe('RecordPage batch confirmation', () => {
  beforeEach(() => {
    Object.assign(URL, { createObjectURL: () => 'blob:photo', revokeObjectURL: () => {} });
  });
  afterEach(() => {
    Reflect.deleteProperty(URL, 'createObjectURL');
    Reflect.deleteProperty(URL, 'revokeObjectURL');
  });

  const summary = () => screen.getByRole('dialog', { name: 'Check your sightings' });
  const querySummary = () => screen.queryByRole('dialog', { name: 'Check your sightings' });
  const summaryGull = (n: number) => within(within(summary()).getByRole('listitem', { name: `Gull ${n}` }));
  const confirmButton = () => within(summary()).getByRole('button', { name: 'Confirm and save 2 gulls' });

  async function reviewTwoGulls(onSubmitBatch = vi.fn().mockResolvedValue([]), beforeSaving?: () => Promise<void>) {
    renderPage(undefined, vi.fn(), onSubmitBatch);
    await userEvent.click(severalTab());
    await fillSharedFields();
    await userEvent.type(gullRing(1), 'J64');
    await userEvent.type(gullRing(2), 'J65');
    await beforeSaving?.();
    await userEvent.click(screen.getByRole('button', { name: 'Save 2 gulls' }));
    return onSubmitBatch;
  }

  it('opens a summary instead of sending', async () => {
    const onSubmitBatch = await reviewTwoGulls();

    expect(summary()).toHaveAttribute('open');
    expect(onSubmitBatch).not.toHaveBeenCalled();
  });

  it('shows the shared details and the pin in the summary', async () => {
    await reviewTwoGulls(undefined, async () => {
      await userEvent.type(emailInput(), 'ann@example.com');
      await userEvent.click(screen.getByRole('checkbox'));
    });

    const dialog = within(summary());
    expect(dialog.getByText('1 October 2026')).toBeInTheDocument();
    expect(dialog.getByText('36.7509, -4.0527')).toBeInTheDocument();
    expect(dialog.getByTestId('pin-preview')).toHaveTextContent('36.7509 -4.0527');
    expect(dialog.getByText('Anonymous')).toBeInTheDocument();
    expect(dialog.getByText('ann@example.com')).toBeInTheDocument();
    expect(dialog.getByText('Yes, for these gulls')).toBeInTheDocument();
  });

  it('lists every gull with its details and photos', async () => {
    await reviewTwoGulls(undefined, async () => {
      await userEvent.click(gull(2).getByRole('button', { name: 'Dead' }));
      await userEvent.type(gull(2).getByLabelText('Condition / behaviour notes'), 'Limping');
      await userEvent.upload(gull(2).getByLabelText(/Add photos/), [
        new File(['a'], 'a.jpg', { type: 'image/jpeg' }),
        new File(['b'], 'b.jpg', { type: 'image/jpeg' }),
      ]);
      await gull(2).findByText('2 of 5 photos added');
    });

    expect(summaryGull(1).getByText('Blue J64')).toBeInTheDocument();
    expect(summaryGull(1).getByText('Lesser Black-backed Gull')).toBeInTheDocument();
    expect(summaryGull(1).getByText('Alive')).toBeInTheDocument();
    expect(summaryGull(1).getByText('No photos')).toBeInTheDocument();
    expect(summaryGull(2).getByText('Blue J65')).toBeInTheDocument();
    expect(summaryGull(2).getByText('Dead')).toBeInTheDocument();
    expect(summaryGull(2).getByText('Limping')).toBeInTheDocument();
    expect(summaryGull(2).getByRole('img', { name: 'Gull 2 photo 1' })).toBeInTheDocument();
    expect(summaryGull(2).getByRole('img', { name: 'Gull 2 photo 2' })).toBeInTheDocument();
  });

  it('cancels without sending and keeps the form', async () => {
    const onSubmitBatch = await reviewTwoGulls();

    await userEvent.click(within(summary()).getByRole('button', { name: 'Cancel' }));

    expect(querySummary()).not.toBeInTheDocument();
    expect(onSubmitBatch).not.toHaveBeenCalled();
    expect(gullRing(1).value).toBe('J64');
    expect(gullRing(2).value).toBe('J65');
    expect(dateInput().value).toBe('2026-10-01');
  });

  it('cancels on Escape', async () => {
    const onSubmitBatch = await reviewTwoGulls();

    fireEvent(summary(), new Event('cancel', { cancelable: true }));

    expect(querySummary()).not.toBeInTheDocument();
    expect(onSubmitBatch).not.toHaveBeenCalled();
  });

  it('sends once when confirmed', async () => {
    const onSubmitBatch = await reviewTwoGulls();

    await userEvent.click(confirmButton());

    expect(querySummary()).not.toBeInTheDocument();
    expect(onSubmitBatch).toHaveBeenCalledTimes(1);
  });
});

describe('RecordPage several gulls guide', () => {
  beforeEach(() => localStorage.removeItem('fh.batchGuideSeen'));

  const guideName = { name: 'Recording several gulls' };
  const guide = () => within(screen.getByRole('dialog', guideName));
  const queryGuide = () => screen.queryByRole('dialog', guideName);
  const press = (name: string) => userEvent.click(guide().getByRole('button', { name }));

  it('opens the guide the first time several gulls is chosen', async () => {
    renderPage();
    expect(queryGuide()).not.toBeInTheDocument();

    await userEvent.click(severalTab());

    expect(guide().getByText('Step 1 of 4')).toBeInTheDocument();
  });

  it('walks through the steps with Back and Next', async () => {
    renderPage();
    await userEvent.click(severalTab());
    const heading = () => guide().getByRole('heading', { level: 3 }).textContent;
    const first = heading();
    expect(guide().queryByRole('button', { name: 'Back' })).not.toBeInTheDocument();

    await press('Next');

    expect(guide().getByText('Step 2 of 4')).toBeInTheDocument();
    expect(heading()).not.toBe(first);

    await press('Back');
    expect(heading()).toBe(first);

    await press('Next');
    await press('Next');
    await press('Next');
    expect(guide().getByText('Step 4 of 4')).toBeInTheDocument();
    expect(guide().queryByRole('button', { name: 'Next' })).not.toBeInTheDocument();
    expect(guide().queryByRole('button', { name: 'Skip' })).not.toBeInTheDocument();

    await press('Got it');
    expect(queryGuide()).not.toBeInTheDocument();
    expect(localStorage.getItem('fh.batchGuideSeen')).not.toBeNull();
  });

  it('shows the desktop screenshot on wide screens and the mobile one otherwise', async () => {
    renderPage();
    await userEvent.click(severalTab());
    const names = ['1-shared-details', '2-add-gulls', '3-confirm', '4-results'];

    for (const [index, name] of names.entries()) {
      if (index > 0) await press('Next');
      const image = guide().getByRole('img');
      const wide = image.closest('picture')?.querySelector('source');

      expect(wide).toHaveAttribute('media', '(min-width: 1024px)');
      expect(wide).toHaveAttribute('srcset', `/guide/batch/${name}-desktop.webp`);
      expect(image).toHaveAttribute('src', `/guide/batch/${name}.webp`);
    }
  });

  it('does not open again after being skipped', async () => {
    const { unmount } = renderPage();
    await userEvent.click(severalTab());

    await press('Skip');

    expect(queryGuide()).not.toBeInTheDocument();
    await userEvent.click(singleTab());
    await userEvent.click(severalTab());
    expect(queryGuide()).not.toBeInTheDocument();

    unmount();
    renderPage();
    await userEvent.click(severalTab());
    expect(queryGuide()).not.toBeInTheDocument();
  });

  it('remembers the guide when closed with Escape', async () => {
    renderPage();
    await userEvent.click(severalTab());

    fireEvent(screen.getByRole('dialog', guideName), new Event('cancel', { cancelable: true }));

    expect(queryGuide()).not.toBeInTheDocument();
    expect(localStorage.getItem('fh.batchGuideSeen')).not.toBeNull();
  });

  it('reopens the guide from the link', async () => {
    localStorage.setItem('fh.batchGuideSeen', '1');
    renderPage();
    await userEvent.click(severalTab());

    await userEvent.click(screen.getByRole('button', { name: 'How does it work?' }));

    expect(guide().getByText('Step 1 of 4')).toBeInTheDocument();
  });
});

describe('RecordPage submission errors', () => {
  const problem = (code: string, message: string) => new ApiError(message, 422, {}, code);
  const keyReused = () => problem('idempotency_key_reused', 'This sighting was already recorded with different details.');
  const saveAsNewButton = () => screen.queryByRole('button', { name: 'Save as a new sighting' });

  it('offers to save as new when the key was already used', async () => {
    renderPage(undefined, vi.fn().mockRejectedValue(keyReused()));

    await fillRequiredFields();
    await userEvent.click(saveButton());

    expect(screen.getByText(/already recorded with different details/)).toBeInTheDocument();
    expect(screen.getByText(/Your earlier attempt was saved/)).toBeInTheDocument();
    expect(saveAsNewButton()).toBeInTheDocument();
  });

  it('saves with a new id when the observer chooses to save as new', async () => {
    const onSubmit = vi.fn().mockRejectedValueOnce(keyReused()).mockResolvedValue(undefined);
    renderPage(undefined, onSubmit);

    await fillRequiredFields();
    await userEvent.click(saveButton());
    await userEvent.click(screen.getByRole('button', { name: 'Save as a new sighting' }));

    expect(onSubmit).toHaveBeenCalledTimes(2);
    expect(sentId(onSubmit, 1)).toMatch(GUID_RE);
    expect(sentId(onSubmit, 1)).not.toBe(sentId(onSubmit, 0));
    expect(saveAsNewButton()).not.toBeInTheDocument();
    expect(ringInput().value).toBe('');
  });

  it('does not offer to save as new for other errors', async () => {
    renderPage(undefined, vi.fn().mockRejectedValue(problem('species_mismatch', 'The specie is not correct')));

    await fillRequiredFields();
    await userEvent.click(saveButton());

    expect(screen.getByText('The specie is not correct')).toBeInTheDocument();
    expect(saveAsNewButton()).not.toBeInTheDocument();
  });

  it('discards the id when the submission was removed', async () => {
    const onSubmit = vi
      .fn()
      .mockRejectedValueOnce(problem('submission_deleted', 'This sighting was removed by an administrator.'))
      .mockResolvedValue(undefined);
    renderPage(undefined, onSubmit);

    await fillRequiredFields();
    await userEvent.click(saveButton());
    expect(screen.getByText('This sighting was removed by an administrator.')).toBeInTheDocument();
    expect(saveAsNewButton()).not.toBeInTheDocument();
    await userEvent.click(saveButton());

    expect(sentId(onSubmit, 1)).toMatch(GUID_RE);
    expect(sentId(onSubmit, 1)).not.toBe(sentId(onSubmit, 0));
  });
});
