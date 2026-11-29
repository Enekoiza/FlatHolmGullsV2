import type { ComponentProps } from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { RecordPage } from './RecordPage';
import type { SubmitPayload } from './RecordPage';
import { ApiError } from '../services/api';

vi.mock('../maps', () => ({ RecordMap: () => null }));

const COLOURS = ['Blue', 'Orange'];

function renderPage(initialValues?: ComponentProps<typeof RecordPage>['initialValues'], onSubmit = vi.fn().mockResolvedValue(undefined)) {
  return render(
    <MemoryRouter>
      <RecordPage onSubmit={onSubmit} colours={COLOURS} initialValues={initialValues} />
    </MemoryRouter>,
  );
}

const nameInput = () => screen.getByPlaceholderText<HTMLInputElement>('Your name');
const emailInput = () => screen.getByPlaceholderText<HTMLInputElement>('you@example.com');
const ringInput = () => screen.getByPlaceholderText<HTMLInputElement>(/e\.g\. F:J64/);
const rememberSwitch = () => screen.getByRole('switch', { name: /remember my name and email/i });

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
