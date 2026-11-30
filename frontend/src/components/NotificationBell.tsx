import { useCallback, useEffect, useRef, useState } from 'react';
import * as api from '../services/api';
import { ApiError } from '../services/api';
import type { Notification } from '../services/api';
import { BellIcon, CheckIcon } from './icons';

const POLL_MS = 60_000;

export function NotificationBell() {
  const [items, setItems] = useState<Notification[]>([]);
  // The server caps the visible list at 200 but always reports the true unread count (see
  // NotificationsQueryHandler) — the badge must show that real total, not items.length, or an
  // admin with a large backlog sees a number smaller than what's actually pending.
  const [total, setTotal] = useState(0);
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const panelRef = useRef<HTMLDivElement>(null);
  // A 60s poll can still be in flight when the admin marks something read; if it resolves
  // afterwards it would otherwise overwrite the optimistic removal and resurrect the item.
  // Track ids we've locally marked read so any poll response is filtered against them too.
  const pendingReadIdsRef = useRef<Set<number>>(new Set());

  // Set once a silent background call confirms the token is dead (a 401), so further background
  // ticks stop polling with it instead of quietly re-401ing every 60s forever — there is nothing
  // useful to show without a token anyway, and only an explicit user action can restore one.
  const authDeadRef = useRef(false);

  // Background ticks (the interval and the visibilitychange refresh) pass silent:true — an
  // expired/invalid token discovered by an unattended poll must not force-navigate the admin
  // away from whatever they're doing (e.g. an in-progress, unsaved edit in AdminPage), since
  // that would silently discard it. The mount-time load is a real (if implicit) user action —
  // the admin just opened or reloaded the page — so it's allowed to trigger the normal redirect.
  const load = useCallback(async (options: { silent?: boolean } = {}) => {
    if (authDeadRef.current) return;
    try {
      const res = await api.getNotifications(options);
      const pending = pendingReadIdsRef.current;
      const visible = pending.size === 0 ? res.notifications : res.notifications.filter((n) => !pending.has(n.id));
      setItems(visible);
      setTotal(Math.max(res.total - pending.size, visible.length));
    } catch (err) {
      if (options.silent && err instanceof ApiError && err.status === 401) {
        authDeadRef.current = true;
      }
      // A failed poll is not worth interrupting the admin for; the next one may work.
    }
  }, []);

  useEffect(() => {
    void load();
    // A background tab has no reason to poll every 60s indefinitely — skip ticks while hidden,
    // and refresh immediately on return so the badge isn't stale after switching back.
    const id = setInterval(() => {
      if (!document.hidden) void load({ silent: true });
    }, POLL_MS);
    const onVisible = () => {
      if (!document.hidden) void load({ silent: true });
    };
    document.addEventListener('visibilitychange', onVisible);
    return () => {
      clearInterval(id);
      document.removeEventListener('visibilitychange', onVisible);
    };
  }, [load]);

  // Close the panel when pressing or activating anything outside it.
  useEffect(() => {
    if (!open) return;
    const onClick = (e: MouseEvent) => {
      // The event path is fixed at dispatch, so it still holds a control that removed itself.
      const panel = panelRef.current;
      if (!panel || !e.composedPath().includes(panel)) setOpen(false);
    };
    // Activating a control with Enter or Space fires a click with detail 0 and no pointerdown before it.
    const onKeyboardClick = (e: MouseEvent) => {
      if (e.detail === 0) onClick(e);
    };
    document.addEventListener('mousedown', onClick);
    document.addEventListener('click', onKeyboardClick);
    return () => {
      document.removeEventListener('mousedown', onClick);
      document.removeEventListener('click', onKeyboardClick);
    };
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
    setTotal((t) => Math.max(t - ids.length, 0));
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
      setTotal((t) => t + removed.length);
      setBusy(false);
      return false;
    }
  };

  const markAll = async () => {
    // An empty ids array means "mark every pending notification for this admin" server-side
    // (see MarkNotificationsReadCommandHandler) — not just the visible, 200-capped list — so a
    // backlog larger than the cap is fully cleared, not just its first page.
    const previousItems = items;
    const previousTotal = total;
    const visibleIds = items.map((n) => n.id);
    setBusy(true);
    visibleIds.forEach((id) => pendingReadIdsRef.current.add(id));
    setItems([]);
    setTotal(0);
    try {
      await api.markNotificationsRead([]);
      setBusy(false);
      setOpen(false);
    } catch {
      visibleIds.forEach((id) => pendingReadIdsRef.current.delete(id));
      setItems(previousItems);
      setTotal(previousTotal);
      setBusy(false);
    }
  };

  return (
    <div ref={panelRef} className="relative">
      <button
        onClick={() => setOpen((o) => !o)}
        aria-label={`Notifications${total ? ` (${total} unread)` : ''}`}
        className="relative flex cursor-pointer items-center rounded-[9px] border border-white/20 px-[13px] py-[9px] text-[#cfe0e0]"
      >
        <BellIcon />
        {total > 0 && (
          <span className="absolute -right-1.5 -top-1.5 min-w-[18px] rounded-full bg-rust px-1 text-center text-[10.5px] font-bold leading-[18px] text-white">
            {total}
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
                onClick={() => void markAll()}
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
                    onClick={() => void markRead([n.id])}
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
