import { useCallback, useEffect, useRef, useState } from 'react';
import * as api from '../services/api';
import type { Notification } from '../services/api';
import { BellIcon, CheckIcon } from './icons';

const POLL_MS = 60_000;

export function NotificationBell() {
  const [items, setItems] = useState<Notification[]>([]);
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const panelRef = useRef<HTMLDivElement>(null);
  // A 60s poll can still be in flight when the admin marks something read; if it resolves
  // afterwards it would otherwise overwrite the optimistic removal and resurrect the item.
  // Track ids we've locally marked read so any poll response is filtered against them too.
  const pendingReadIdsRef = useRef<Set<number>>(new Set());

  const load = useCallback(async () => {
    try {
      const res = await api.getNotifications();
      const pending = pendingReadIdsRef.current;
      setItems(pending.size === 0 ? res.notifications : res.notifications.filter((n) => !pending.has(n.id)));
    } catch {
      // A failed poll is not worth interrupting the admin for; the next one may work.
    }
  }, []);

  useEffect(() => {
    load();
    // A background tab has no reason to poll every 60s indefinitely — skip ticks while hidden,
    // and refresh immediately on return so the badge isn't stale after switching back.
    const id = setInterval(() => {
      if (!document.hidden) load();
    }, POLL_MS);
    const onVisible = () => {
      if (!document.hidden) load();
    };
    document.addEventListener('visibilitychange', onVisible);
    return () => {
      clearInterval(id);
      document.removeEventListener('visibilitychange', onVisible);
    };
  }, [load]);

  // Close the panel when clicking anywhere outside it.
  useEffect(() => {
    if (!open) return;
    const onClick = (e: MouseEvent) => {
      if (!panelRef.current?.contains(e.target as Node)) setOpen(false);
    };
    document.addEventListener('mousedown', onClick);
    return () => document.removeEventListener('mousedown', onClick);
  }, [open]);

  const markRead = async (ids: number[]): Promise<boolean> => {
    setBusy(true);
    ids.forEach((id) => pendingReadIdsRef.current.add(id));
    let removed: Notification[] = [];
    // Drop them straight away so the panel feels instant, and restore on failure. Reading off
    // the latest state via the functional updater (not a render-time snapshot) means a poll
    // that lands in between isn't silently discarded if this later fails and has to roll back.
    setItems((current) => {
      removed = current.filter((n) => ids.includes(n.id));
      return current.filter((n) => !ids.includes(n.id));
    });
    try {
      await api.markNotificationsRead(ids);
      setBusy(false);
      // Deliberately NOT cleared on success: the server never returns an already-read
      // notification again, so keeping these ids filtered forever costs nothing and closes the
      // window where a GET that started before this POST resolves after it and resurrects the
      // item. Only a failed attempt (below) needs the filter lifted, since the item goes back
      // into view and a future poll response legitimately contains it again.
      return true;
    } catch {
      ids.forEach((id) => pendingReadIdsRef.current.delete(id));
      // Restore in id-descending order (matching the server's newest-first ordering) rather
      // than appending at the end, so a failed mark-read doesn't reshuffle the list.
      setItems((current) => [...current, ...removed].sort((a, b) => b.id - a.id));
      setBusy(false);
      return false;
    }
  };

  const markAll = async () => {
    const succeeded = await markRead(items.map((n) => n.id));
    if (succeeded) setOpen(false);
  };

  return (
    <div ref={panelRef} className="relative">
      <button
        onClick={() => setOpen((o) => !o)}
        aria-label={`Notifications${items.length ? ` (${items.length} unread)` : ''}`}
        className="relative flex cursor-pointer items-center rounded-[9px] border border-white/20 px-[13px] py-[9px] text-[#cfe0e0]"
      >
        <BellIcon />
        {items.length > 0 && (
          <span className="absolute -right-1.5 -top-1.5 min-w-[18px] rounded-full bg-rust px-1 text-center text-[10.5px] font-bold leading-[18px] text-white">
            {items.length}
          </span>
        )}
      </button>

      {open && (
        <div className="absolute right-0 top-[calc(100%+8px)] z-[1300] w-[340px] max-w-[calc(100vw-32px)] overflow-hidden rounded-xl border border-line bg-cream shadow-[0_10px_30px_rgba(6,20,26,0.3)]">
          <div className="flex items-center justify-between gap-2 border-b border-line-3 px-4 py-3">
            <span className="text-[12px] font-bold uppercase tracking-[0.08em] text-slate-2">
              Notifications
            </span>
            {items.length > 0 && (
              <button
                onClick={markAll}
                disabled={busy}
                className="cursor-pointer text-[12px] font-semibold text-teal disabled:opacity-50"
              >
                Mark all as read
              </button>
            )}
          </div>

          {items.length === 0 ? (
            <div className="px-4 py-6 text-center text-[13.5px] text-sand">You're all caught up.</div>
          ) : (
            <ul className="m-0 flex max-h-[380px] list-none flex-col overflow-y-auto p-0">
              {items.map((n) => (
                <li key={n.id} className="flex items-start gap-2 border-b border-line-3 px-4 py-3 last:border-b-0">
                  <div className="min-w-0 flex-1">
                    <div className="text-[13.5px] leading-snug text-ink">{n.message}</div>
                    <div className="mt-1 font-mono text-[11.5px] text-sand">{n.createdDisplay}</div>
                  </div>
                  <button
                    onClick={() => markRead([n.id])}
                    disabled={busy}
                    aria-label="Mark as read"
                    title="Mark as read"
                    className="mt-0.5 flex-none cursor-pointer rounded-full border border-[#cdbfa2] bg-white p-1 text-[#1c6b4a] disabled:opacity-50"
                  >
                    <CheckIcon width={14} height={14} />
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </div>
  );
}
