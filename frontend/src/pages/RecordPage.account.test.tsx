import { useState } from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { RecordPage } from './RecordPage';
import { ApiError, SESSION_ENDED } from '../services/api';

vi.mock('../maps', () => ({
  RecordMap: () => <div />,
  PinPreviewMap: () => <div />,
}));

const account = { firstName: 'Ana', surname: 'Bee', email: 'ana@example.org' };

function page(
  signedInAs: typeof account | null,
  onSubmit = vi.fn().mockResolvedValue(undefined),
  onSubmitBatch = vi.fn().mockResolvedValue([]),
) {
  return (
    <MemoryRouter>
      <RecordPage
        account={signedInAs}
        onSubmit={onSubmit}
        onSubmitBatch={onSubmitBatch}
        onBatchSaved={vi.fn()}
        colours={['Blue']}
      />
    </MemoryRouter>
  );
}

const follow = () => screen.getByRole('checkbox', { name: /whenever someone else reports/i });

const signedOutNotice = /From here on, sightings are sent without your account/;

async function fillDateAndPlace() {
  await userEvent.type(document.querySelector('input[type="date"]') as HTMLInputElement, '2026-10-01');
  await userEvent.type(screen.getByPlaceholderText(/e\.g\. .*36\.7509/), '36.7509, -4.0527');
  await userEvent.click(screen.getByRole('button', { name: 'Search' }));
}

async function openBatchConfirmation() {
  await userEvent.click(screen.getByRole('tab', { name: 'Several gulls' }));
  const [first, second] = screen.getAllByPlaceholderText(/e\.g\. F:J64/);
  await userEvent.type(first, 'J64');
  await userEvent.type(second, 'J65');
  await fillDateAndPlace();
  await userEvent.click(screen.getByRole('button', { name: 'Save 2 gulls' }));
}

async function saveOneGull() {
  await userEvent.type(screen.getByPlaceholderText(/e\.g\. F:J64/), 'J64');
  await fillDateAndPlace();
  await userEvent.click(screen.getByRole('button', { name: 'Save sighting' }));
}

beforeEach(() => localStorage.setItem('fh.batchGuideSeen', '1'));
afterEach(() => localStorage.clear());

describe('RecordPage with a signed-in account', () => {
  it('hides the name and email fields but keeps the follow toggle', () => {
    render(page(account));

    expect(screen.queryByPlaceholderText('Your name')).not.toBeInTheDocument();
    expect(screen.queryByPlaceholderText('you@example.com')).not.toBeInTheDocument();
    expect(screen.queryByRole('switch', { name: /remember my name/i })).not.toBeInTheDocument();
    expect(screen.getByText(/Ana Bee/)).toBeInTheDocument();
    expect(follow()).not.toBeChecked();
  });

  it('brings the fields back, filled in, when the session ends', () => {
    const view = render(page(account));

    view.rerender(page(null));

    expect(screen.getByPlaceholderText<HTMLInputElement>('Your name').value).toBe('Ana Bee');
    expect(screen.getByPlaceholderText<HTMLInputElement>('you@example.com').value).toBe('ana@example.org');
  });

  it('keeps what was typed when the session ends', async () => {
    const view = render(page(account));
    await userEvent.type(screen.getByPlaceholderText(/e\.g\. F:J64/), 'J64');

    view.rerender(page(null));

    expect(screen.getByPlaceholderText<HTMLInputElement>(/e\.g\. F:J64/).value).toBe('J64');
  });

  it('says that the session has ended', () => {
    const view = render(page(account));

    view.rerender(page(null));

    expect(screen.getByRole('alert')).toHaveTextContent(signedOutNotice);
  });

  it('closes the batch confirmation when the session ends', async () => {
    const view = render(page(account));
    await openBatchConfirmation();
    expect(screen.getByRole('button', { name: 'Confirm and save 2 gulls' })).toBeInTheDocument();

    view.rerender(page(null));

    expect(screen.queryByRole('button', { name: 'Confirm and save 2 gulls' })).not.toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent(signedOutNotice);
  });

  it('shows no notice on a form opened while signed out', () => {
    render(page(null));

    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('does not claim that nothing was saved after a partly saved batch', async () => {
    const onSubmitBatch = vi.fn().mockResolvedValue([
      { index: 0, saved: true, spotId: 1, publicId: 'bird-0' },
      { index: 1, saved: false, code: 'unexpected_error', message: 'Server problem' },
    ]);
    const view = render(page(account, undefined, onSubmitBatch));
    await openBatchConfirmation();
    await userEvent.click(screen.getByRole('button', { name: 'Confirm and save 2 gulls' }));
    expect(await screen.findByText('Saved')).toBeInTheDocument();

    view.rerender(page(null, undefined, onSubmitBatch));

    expect(screen.getByText(signedOutNotice).closest('[role="alert"]')).not.toBeNull();
    expect(screen.queryByText(/nothing was saved/)).not.toBeInTheDocument();
    expect(screen.getByPlaceholderText('Your name')).toBeDisabled();
    expect(screen.getByPlaceholderText<HTMLInputElement>('Your name').value).toBe('Ana Bee');
  });

  it('removes the notice when the account comes back', () => {
    const view = render(page(account));
    view.rerender(page(null));

    view.rerender(page(account));

    expect(screen.queryByText(signedOutNotice)).not.toBeInTheDocument();
  });

  it('keeps any other error when the account comes back', async () => {
    const onSubmit = vi.fn().mockRejectedValue(new Error('Server problem'));
    const view = render(page(account, onSubmit));
    view.rerender(page(null, onSubmit));
    await saveOneGull();
    expect(await screen.findByText('Server problem')).toBeInTheDocument();

    view.rerender(page(account, onSubmit));

    expect(screen.getByText('Server problem')).toBeInTheDocument();
  });

  it('keeps the message of a rejected submission', async () => {
    function SessionRejectedOnSave() {
      const [signedIn, setSignedIn] = useState<typeof account | null>(account);
      return page(signedIn, vi.fn(() => {
        setSignedIn(null);
        return Promise.reject(new ApiError(SESSION_ENDED, 401, {}, 'session_expired'));
      }));
    }
    render(<SessionRejectedOnSave />);

    await saveOneGull();

    expect(await screen.findByText(SESSION_ENDED)).toBeInTheDocument();
    expect(screen.queryByText(signedOutNotice)).not.toBeInTheDocument();
  });
});
