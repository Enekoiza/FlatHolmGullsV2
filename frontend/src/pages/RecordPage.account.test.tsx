import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { RecordPage } from './RecordPage';
import { SESSION_ENDED } from '../services/api';

vi.mock('../maps', () => ({
  RecordMap: () => <div />,
  PinPreviewMap: () => <div />,
}));

const account = { firstName: 'Ana', surname: 'Bee', email: 'ana@example.org' };

function page(signedInAs: typeof account | null, onSubmit = vi.fn().mockResolvedValue(undefined)) {
  return (
    <MemoryRouter>
      <RecordPage
        account={signedInAs}
        onSubmit={onSubmit}
        onSubmitBatch={vi.fn().mockResolvedValue([])}
        onBatchSaved={vi.fn()}
        colours={['Blue']}
      />
    </MemoryRouter>
  );
}

const follow = () => screen.getByRole('checkbox', { name: /whenever someone else reports/i });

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

    expect(screen.getByText(SESSION_ENDED)).toBeInTheDocument();
  });

  it('closes the batch confirmation when the session ends', async () => {
    const view = render(page(account));
    await userEvent.click(screen.getByRole('tab', { name: 'Several gulls' }));
    const [first, second] = screen.getAllByPlaceholderText(/e\.g\. F:J64/);
    await userEvent.type(first, 'J64');
    await userEvent.type(second, 'J65');
    await userEvent.type(document.querySelector('input[type="date"]') as HTMLInputElement, '2026-10-01');
    await userEvent.type(screen.getByPlaceholderText(/e\.g\. .*36\.7509/), '36.7509, -4.0527');
    await userEvent.click(screen.getByRole('button', { name: 'Search' }));
    await userEvent.click(screen.getByRole('button', { name: 'Save 2 gulls' }));
    expect(screen.getByRole('button', { name: 'Confirm and save 2 gulls' })).toBeInTheDocument();

    view.rerender(page(null));

    expect(screen.queryByRole('button', { name: 'Confirm and save 2 gulls' })).not.toBeInTheDocument();
    expect(screen.getByText(SESSION_ENDED)).toBeInTheDocument();
  });

  it('shows no notice on a form opened while signed out', () => {
    render(page(null));

    expect(screen.queryByText(SESSION_ENDED)).not.toBeInTheDocument();
  });
});
