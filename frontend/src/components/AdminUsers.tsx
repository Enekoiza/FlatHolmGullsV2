import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ConfirmDialog } from './ConfirmDialog';
import { PageHeader } from './PageHeader';
import { Skeleton } from './Skeleton';
import { CARD, NOTICE, SECONDARY_BUTTON, TEXT_LINK } from './account/styles';
import { DM_INPUT, DM_LABEL } from './form-styles';
import * as api from '../services/api';

type Action = { kind: 'ban' | 'unban' | 'delete'; user: api.AdminUser };

const STATUS_STYLE: Record<api.AdminUser['status'], string> = {
  active: 'bg-[#1c6b4a]',
  banned: 'bg-[#b8371f]',
  unconfirmed: 'bg-[#8a6d2f]',
};

const shortDate = (value: string | null) =>
  value ? new Date(value).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' }) : 'Never';

export function AdminUsers() {
  const [users, setUsers] = useState<api.AdminUser[] | null>(null);
  const [error, setError] = useState('');
  const [action, setAction] = useState<Action | null>(null);
  const [reason, setReason] = useState('');

  const load = useCallback(
    () =>
      api
        .getAdminUsers()
        .then((loaded) => {
          setUsers(loaded);
          setError('');
        })
        .catch((e) => setError(e instanceof Error ? e.message : 'Could not load the accounts.')),
    [],
  );

  useEffect(() => {
    void load();
  }, [load]);

  const run = async ({ kind, user }: Action) => {
    if (kind === 'ban') await api.banUser(user.id, reason.trim());
    else if (kind === 'unban') await api.unbanUser(user.id);
    else await api.deleteUser(user.id);
    await load();
  };

  const ask = (kind: Action['kind'], user: api.AdminUser) => {
    setReason('');
    setAction({ kind, user });
  };

  const name = action ? `${action.user.firstName} ${action.user.surname}` : '';

  return (
    <div>
      <PageHeader size="admin" title="Users" description="People with an account." />

      {error && (
        <div role="alert" className={NOTICE}>
          {error}
        </div>
      )}
      {!error && users === null && <Skeleton variant="page" />}
      {users?.length === 0 && <div className={CARD}>No accounts yet.</div>}

      <ul className="flex flex-col gap-3">
        {users?.map((user) => (
          <li key={user.id} className={`${CARD} flex flex-wrap items-start justify-between gap-4`}>
            <div className="min-w-0 text-[13.5px] text-slate">
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-[15px] font-bold text-ink">
                  {user.firstName} {user.surname}
                </span>
                <span className={`rounded-full px-2.5 py-0.5 text-[12px] font-semibold text-white ${STATUS_STYLE[user.status]}`}>
                  {user.status}
                </span>
              </div>
              <div className="break-words">{user.email}</div>
              <div>
                Registered {shortDate(user.registeredAtUtc)} · Last sign-in {shortDate(user.lastLoginAtUtc)}
              </div>
              <Link to={`/admin/sightings?userId=${encodeURIComponent(user.id)}`} className={TEXT_LINK}>
                {user.sightingCount} sighting{user.sightingCount === 1 ? '' : 's'}
              </Link>
              {user.followedBirds.length > 0 && (
                <div>
                  Follows{' '}
                  {user.followedBirds.map((bird) => (
                    <Link
                      key={bird.ring}
                      to={`/bird/${encodeURIComponent(bird.birdPublicId ?? bird.ring)}`}
                      className={`${TEXT_LINK} mr-2 font-mono`}
                    >
                      {bird.ring}
                    </Link>
                  ))}
                </div>
              )}
              {user.banReason && <div>Ban reason: {user.banReason}</div>}
            </div>
            <div className="flex flex-wrap gap-2">
              {user.status === 'banned' ? (
                <button type="button" onClick={() => ask('unban', user)} className={SECONDARY_BUTTON}>
                  Unban
                </button>
              ) : (
                <button type="button" onClick={() => ask('ban', user)} className={SECONDARY_BUTTON}>
                  Ban
                </button>
              )}
              <button type="button" onClick={() => ask('delete', user)} className={SECONDARY_BUTTON}>
                Delete
              </button>
            </div>
          </li>
        ))}
      </ul>

      {action && (
        <ConfirmDialog
          title={action.kind === 'ban' ? `Ban ${name}?` : action.kind === 'unban' ? `Unban ${name}?` : `Delete ${name}?`}
          confirmLabel={
            action.kind === 'ban' ? 'Ban account' : action.kind === 'unban' ? 'Unban account' : 'Delete account'
          }
          onConfirm={() => run(action)}
          onClose={() => setAction(null)}
        >
          {action.kind === 'ban' && (
            <>
              <p className="text-[14px] text-slate">
                They will be signed out and unable to sign in. Their sightings stay, and they can still record without
                an account.
              </p>
              <label className="block">
                <span className={DM_LABEL}>Reason (only you see it)</span>
                <input value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} className={DM_INPUT} />
              </label>
            </>
          )}
          {action.kind === 'unban' && <p className="text-[14px] text-slate">They will be able to sign in again.</p>}
          {action.kind === 'delete' && (
            <p className="text-[14px] text-slate">
              The account and the birds it follows are removed. Its sightings stay, with the name and email. The same
              email can register again. This cannot be undone.
            </p>
          )}
        </ConfirmDialog>
      )}
    </div>
  );
}
