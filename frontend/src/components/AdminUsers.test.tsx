import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { AdminUsers } from './AdminUsers';
import * as api from '../services/api';

vi.mock('../services/api');

const user = (status: api.AdminUser['status']): api.AdminUser => ({
  id: 'u1',
  firstName: 'Ana',
  surname: 'Bee',
  email: 'ana@example.org',
  registeredAtUtc: '2026-10-01T10:00:00Z',
  lastLoginAtUtc: null,
  status,
  banReason: status === 'banned' ? 'Spam' : null,
  sightingCount: 3,
  followedBirds: [{ ring: 'J64', birdPublicId: 'abc' }],
});

const renderUsers = () =>
  render(
    <MemoryRouter>
      <AdminUsers />
    </MemoryRouter>,
  );

const dialog = () => within(screen.getByRole('dialog'));

beforeEach(() => vi.resetAllMocks());

describe('AdminUsers', () => {
  it('says so when there are no accounts', async () => {
    vi.mocked(api.getAdminUsers).mockResolvedValue([]);
    renderUsers();

    expect(await screen.findByText(/no accounts yet/i)).toBeInTheDocument();
  });

  it('reports a failure to load', async () => {
    vi.mocked(api.getAdminUsers).mockRejectedValue(new Error('Server unavailable'));
    renderUsers();

    expect(await screen.findByRole('alert')).toHaveTextContent('Server unavailable');
  });

  it('lists each account with a link to its sightings', async () => {
    vi.mocked(api.getAdminUsers).mockResolvedValue([user('active')]);
    renderUsers();

    expect(await screen.findByText('Ana Bee')).toBeInTheDocument();
    expect(screen.getByText('ana@example.org')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: '3 sightings' })).toHaveAttribute('href', '/admin/sightings?userId=u1');
    expect(screen.getByRole('link', { name: 'J64' })).toHaveAttribute('href', '/bird/abc');
  });

  it('bans only after confirmation, with the reason', async () => {
    vi.mocked(api.getAdminUsers).mockResolvedValue([user('active')]);
    renderUsers();

    await userEvent.click(await screen.findByRole('button', { name: 'Ban' }));
    expect(api.banUser).not.toHaveBeenCalled();
    await userEvent.type(dialog().getByLabelText(/reason/i), 'Spam');
    await userEvent.click(dialog().getByRole('button', { name: 'Ban account' }));

    expect(api.banUser).toHaveBeenCalledWith('u1', 'Spam');
  });

  it('unbans after confirmation', async () => {
    vi.mocked(api.getAdminUsers).mockResolvedValue([user('banned')]);
    renderUsers();

    await userEvent.click(await screen.findByRole('button', { name: 'Unban' }));
    await userEvent.click(dialog().getByRole('button', { name: 'Unban account' }));

    expect(api.unbanUser).toHaveBeenCalledWith('u1');
  });

  it('deletes only after confirmation', async () => {
    vi.mocked(api.getAdminUsers).mockResolvedValue([user('banned')]);
    renderUsers();

    await userEvent.click(await screen.findByRole('button', { name: 'Delete' }));
    await userEvent.click(dialog().getByRole('button', { name: 'Cancel' }));
    expect(api.deleteUser).not.toHaveBeenCalled();
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }));
    await userEvent.click(dialog().getByRole('button', { name: 'Delete account' }));

    expect(api.deleteUser).toHaveBeenCalledWith('u1');
  });
});
