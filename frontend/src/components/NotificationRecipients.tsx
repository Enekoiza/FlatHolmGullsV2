import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import * as api from '../services/api';
import type { NotificationRecipient } from '../services/api';
import { CloseIcon, TrashIcon } from './icons';

export function NotificationRecipients() {
  const [rows, setRows] = useState<NotificationRecipient[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [actionError, setActionError] = useState('');
  const [email, setEmail] = useState('');
  const [adding, setAdding] = useState(false);
  const [pendingIds, setPendingIds] = useState<Set<number>>(new Set());

  useEffect(() => {
    let active = true;
    setLoading(true);
    api
      .getAdminNotificationRecipients()
      .then((r) => {
        if (active) {
          setRows(r);
          setLoadError('');
        }
      })
      .catch((e) => {
        if (active) setLoadError(e instanceof Error ? e.message : 'Could not load notification recipients.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  async function handleAdd(e: FormEvent) {
    e.preventDefault();
    const value = email.trim();
    if (!value) return;
    setAdding(true);
    setActionError('');
    try {
      const created = await api.addAdminNotificationRecipient(value);
      setRows((current) => [created, ...(current ?? [])]);
      setEmail('');
    } catch (err) {
      setActionError(err instanceof Error ? err.message : 'Could not add that email.');
    } finally {
      setAdding(false);
    }
  }

  async function toggle(id: number, next: boolean) {
    // Guard per row so a rapid double-click can't fire two overlapping toggles for the same
    // recipient — if the first request fails after the second already succeeded, its rollback
    // would otherwise leave the UI showing the opposite of the server's actual state.
    if (pendingIds.has(id)) return;
    setPendingIds((current) => new Set(current).add(id));
    setRows((current) => (current ?? []).map((r) => (r.id === id ? { ...r, isActive: next } : r)));
    setActionError('');
    try {
      await api.setAdminNotificationRecipientActive(id, next);
    } catch (err) {
      setRows((current) => (current ?? []).map((r) => (r.id === id ? { ...r, isActive: !next } : r)));
      setActionError(err instanceof Error ? err.message : 'Could not update that recipient.');
    } finally {
      setPendingIds((current) => {
        const next = new Set(current);
        next.delete(id);
        return next;
      });
    }
  }

  async function remove(id: number, addressLabel: string) {
    if (!window.confirm(`Remove ${addressLabel} from notification recipients?`)) return;
    setActionError('');
    try {
      await api.deleteAdminNotificationRecipient(id);
      setRows((current) => (current ?? []).filter((r) => r.id !== id));
    } catch (err) {
      setActionError(err instanceof Error ? err.message : 'Could not remove that recipient.');
    }
  }

  const list = rows ?? [];

  return (
    <div className="rounded-2xl border border-line bg-cream p-6 shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
      <div className="mb-1 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">
        Email notifications
      </div>
      <p className="m-0 mb-4 text-[13px] text-sand">
        Every active address below gets a full summary email whenever a new sighting is submitted.
      </p>

      <form onSubmit={(e) => void handleAdd(e)} className="mb-4 flex flex-wrap items-start gap-2.5">
        <input
          type="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          placeholder="name@example.com"
          className="min-w-[220px] flex-1 rounded-[10px] border border-line-2 bg-white px-[13px] py-2.5 text-[14px] text-ink outline-none focus:border-teal"
        />
        <button
          type="submit"
          disabled={adding || !email.trim()}
          className="flex-none cursor-pointer rounded-[10px] border border-rust bg-rust px-4 py-2.5 text-[13.5px] font-semibold text-white disabled:cursor-not-allowed disabled:opacity-50"
        >
          {adding ? 'Adding…' : 'Add'}
        </button>
      </form>

      {actionError && (
        <div className="mb-3 flex items-center justify-between gap-3 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-4 py-2.5 text-[13.5px] text-[#9c3a24]">
          <span>{actionError}</span>
          <button
            onClick={() => setActionError('')}
            aria-label="Dismiss"
            className="flex-none cursor-pointer rounded-full p-0.5 text-[#9c3a24] hover:bg-[#f3d9d0]"
          >
            <CloseIcon width={14} height={14} />
          </button>
        </div>
      )}

      {loading ? (
        <p className="text-[13.5px] text-slate">Loading…</p>
      ) : loadError ? (
        <p className="text-[13.5px] text-[#9c3a24]">{loadError}</p>
      ) : list.length === 0 ? (
        <p className="text-[13px] text-sand">
          No recipients yet — add an email above to start getting notified of new sightings.
        </p>
      ) : (
        <ul className="m-0 flex list-none flex-col gap-2 p-0">
          {list.map((r) => (
            <li
              key={r.id}
              className="flex flex-wrap items-center justify-between gap-2 rounded-[10px] border border-line-2 bg-white px-3.5 py-2.5"
            >
              <span className="font-mono text-[13px] text-ink">{r.email}</span>
              <div className="flex items-center gap-2">
                <button
                  onClick={() => void toggle(r.id, !r.isActive)}
                  disabled={pendingIds.has(r.id)}
                  className={`cursor-pointer rounded-[20px] px-3 py-1 text-[11px] font-bold uppercase tracking-[0.04em] disabled:cursor-not-allowed disabled:opacity-50 ${
                    r.isActive ? 'bg-[#e2f0e8] text-[#1c6b4a]' : 'bg-[#f7ded7] text-[#b8371f]'
                  }`}
                >
                  {r.isActive ? 'Active' : 'Disabled'}
                </button>
                <button
                  onClick={() => void remove(r.id, r.email)}
                  aria-label={`Remove ${r.email}`}
                  title="Remove"
                  className="flex-none cursor-pointer rounded-[8px] border border-line-2 bg-white p-1.5 text-[#b8371f] hover:bg-[#fbeae5]"
                >
                  <TrashIcon width={14} height={14} />
                </button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
