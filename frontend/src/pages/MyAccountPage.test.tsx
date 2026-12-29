import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MyAccountPage } from './MyAccountPage';
import * as api from '../services/api';

vi.mock('../services/api', async (importOriginal) => ({
  ...(await importOriginal<typeof api>()),
  getAccount: vi.fn(),
  updateAccountName: vi.fn(),
  changePassword: vi.fn(),
  deleteAccount: vi.fn(),
}));
vi.mock('../components/PageMeta', () => ({ PageMeta: () => null }));

beforeEach(() => {
  vi.resetAllMocks();
  vi.mocked(api.getAccount).mockResolvedValue({ firstName: 'Ana', surname: 'Bee', email: 'ana@example.org' });
});

const openDelete = async () => {
  await userEvent.click(await screen.findByRole('button', { name: 'Delete my account' }));
  return within(screen.getByRole('dialog'));
};

describe('MyAccountPage', () => {
  it('saves a new name', async () => {
    render(<MyAccountPage onDeleted={vi.fn()} />);

    const surname = await screen.findByLabelText('Surname');
    await userEvent.clear(surname);
    await userEvent.type(surname, 'Cee');
    await userEvent.click(screen.getByRole('button', { name: 'Save name' }));

    expect(api.updateAccountName).toHaveBeenCalledWith('Ana', 'Cee');
    expect(await screen.findByRole('status')).toHaveTextContent(/saved/i);
  });

  it('changes the password with the current one', async () => {
    render(<MyAccountPage onDeleted={vi.fn()} />);

    await userEvent.type(await screen.findByLabelText('Current password'), 'the old password');
    await userEvent.type(screen.getByLabelText(/^new password/i), 'a brand new password');
    await userEvent.type(screen.getByLabelText('Confirm password'), 'a brand new password');
    await userEvent.click(screen.getByRole('button', { name: 'Change password' }));

    expect(api.changePassword).toHaveBeenCalledWith('the old password', 'a brand new password');
  });

  it('explains what stays before deleting, and asks for the password', async () => {
    const onDeleted = vi.fn();
    render(<MyAccountPage onDeleted={onDeleted} />);

    const dialog = await openDelete();
    expect(dialog.getByText(/sightings.*keep your name and email/i)).toBeInTheDocument();
    await userEvent.type(dialog.getByLabelText('Your password'), 'the password');
    await userEvent.click(dialog.getByRole('button', { name: 'Delete account' }));

    expect(api.deleteAccount).toHaveBeenCalledWith('the password');
    expect(onDeleted).toHaveBeenCalled();
  });

  it('stays open when the password is wrong', async () => {
    vi.mocked(api.deleteAccount).mockRejectedValue(new api.ApiError('Wrong password.', 400, {}, 'wrong_password'));
    const onDeleted = vi.fn();
    render(<MyAccountPage onDeleted={onDeleted} />);

    const dialog = await openDelete();
    await userEvent.type(dialog.getByLabelText('Your password'), 'nope');
    await userEvent.click(dialog.getByRole('button', { name: 'Delete account' }));

    expect(await dialog.findByRole('alert')).toHaveTextContent('Wrong password.');
    expect(onDeleted).not.toHaveBeenCalled();
  });
});
