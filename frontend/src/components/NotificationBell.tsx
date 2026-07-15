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

  const load = useCallback(async () => {
    try {
      const res = await api.getNotifications();
      setItems(res.notifications);
    } catch {
      // A failed poll is not worth interrupting the admin for; the next one may work.
    }
  }, []);

  useEffect(() => {
    load();
    const id = setInterval(load, POLL_MS);
    return () => clearInterval(id);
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

  const markRead = async (ids: number[]) => {
    setBusy(true);
    const previous = items;
    // Drop them straight away so the panel feels instant, and restore on failure.
    setItems((current) => current.filter((n) => !ids.includes(n.id)));
    try {
      await api.markNotificationsRead(ids);
    } catch {
      setItems(previous);
    } finally {
      setBusy(false);
    }
  };

  const markAll = async () => {
    await markRead(items.map((n) => n.id));
    setOpen(false);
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
