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
  const edit = async () => userEvent.click(await screen.findByRole('button', { name: 'Edit' }));

  it('shows the name disabled until Edit is pressed', async () => {
    render(<MyAccountPage onDeleted={vi.fn()} />);

    expect(await screen.findByLabelText('First name')).toBeDisabled();
    expect(screen.getByLabelText('Surname')).toBeDisabled();
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument();
  });

  it('turns Edit into Save and enables the fields without saving', async () => {
    render(<MyAccountPage onDeleted={vi.fn()} />);

    await edit();

    expect(screen.getByLabelText('First name')).toBeEnabled();
    expect(screen.getByLabelText('Surname')).toBeEnabled();
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Edit' })).not.toBeInTheDocument();
    expect(api.updateAccountName).not.toHaveBeenCalled();
  });

  it('saves a new name and disables the fields again', async () => {
    render(<MyAccountPage onDeleted={vi.fn()} />);

    await edit();
    const surname = screen.getByLabelText('Surname');
    await userEvent.clear(surname);
    await userEvent.type(surname, 'Cee');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(api.updateAccountName).toHaveBeenCalledWith('Ana', 'Cee');
    expect(await screen.findByRole('status')).toHaveTextContent(/saved/i);
    expect(surname).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Edit' })).toBeInTheDocument();
  });

  it('keeps editing when saving fails', async () => {
    vi.mocked(api.updateAccountName).mockRejectedValue(new Error('Server unavailable.'));
    render(<MyAccountPage onDeleted={vi.fn()} />);

    await edit();
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Server unavailable.');
    expect(screen.getByLabelText('Surname')).toBeEnabled();
  });

  it('changes the password with the current one', async () => {
    render(<MyAccountPage onDeleted={vi.fn()} />);

    await userEvent.type(await screen.findByLabelText('Current password'), 'the old password');
    await userEvent.type(screen.getByLabelText(/^new password/i), 'a brand new password');
    await userEvent.type(screen.getByLabelText('Confirm password'), 'a brand new password');
    await userEvent.click(screen.getByRole('button', { name: 'Change password' }));

    expect(api.changePassword).toHaveBeenCalledWith('the old password', 'a brand new password');
  });

  it('shows deleting the account as a dangerous action', async () => {
    render(<MyAccountPage onDeleted={vi.fn()} />);

    const button = await screen.findByRole('button', { name: 'Delete my account' });
    expect(button).toHaveClass('bg-danger', 'text-white');
    expect(screen.queryByText(/cannot be undone/i)).not.toBeInTheDocument();

    const dialog = await openDelete();
    expect(dialog.getByRole('button', { name: 'Delete account' })).toHaveClass('bg-danger', 'text-white');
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
