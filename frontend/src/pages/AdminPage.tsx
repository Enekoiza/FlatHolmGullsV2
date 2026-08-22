import { useEffect, useMemo, useRef, useState } from 'react';
import type { ChangeEvent, FormEvent, ReactNode } from 'react';
import type { AdminTab, RingColourOption } from '../types';
import { todayIso } from '../utils';
import { AdminMap } from '../maps';
import type { AdminMapPoint } from '../maps';
import { ringColourHex } from '../data/ringColours';
import * as api from '../services/api';
import type {
  AdminBird,
  AdminOverview,
  AdminSpotlog,
  ImportPreview,
  ImportResult,
  Observer,
  SightingRef,
  SightingRow,
  Subscriber,
  VisitorRow,
} from '../services/api';
import { CloseIcon, EyeIcon, FileDownIcon, MailIcon, TrashIcon } from '../components/icons';
import { NotificationRecipients } from '../components/NotificationRecipients';
import { AdminGallery } from '../components/AdminGallery';

interface AdminPageProps {
  tab: AdminTab;
  onOpenSighting: (row: SightingRef) => void | Promise<void>;
  ringColours: RingColourOption[];
  onToggleColour: (name: string) => void;
}

const TH = 'px-4 py-3 text-left text-[11.5px] font-semibold uppercase tracking-[0.06em]';

export function AdminPage({
  tab,
  onOpenSighting,
  ringColours,
  onToggleColour,
}: AdminPageProps) {
  return (
    <div className="mx-auto max-w-[1320px] px-[22px] pb-12 pt-[26px]">
      {tab === 'overview' && <Overview onOpenSighting={onOpenSighting} />}
      {tab === 'sightings' && <Sightings onOpenSighting={onOpenSighting} />}
      {tab === 'gallery' && <AdminGallery />}
      {tab === 'observers' && <Observers />}
      {tab === 'subscribers' && <Subscribers />}
      {tab === 'visitors' && <Visitors />}
      {tab === 'import' && <Import />}
      {tab === 'export' && <Export />}
      {tab === 'data-manipulation' && <DataManipulation ringColours={ringColours} />}
      {tab === 'configuration' && <Configuration colours={ringColours} onToggle={onToggleColour} />}
    </div>
  );
}

/* ---------------------------- Overview ---------------------------- */

function Overview({ onOpenSighting }: { onOpenSighting: (row: SightingRef) => void | Promise<void> }) {
  const [data, setData] = useState<AdminOverview | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    setLoading(true);
    api
      .getAdminOverview()
      .then((d) => {
        if (active) {
          setData(d);
          setError('');
        }
      })
      .catch((e) => {
        if (active) setError(e instanceof Error ? e.message : 'Could not load the overview.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  if (loading) return <PanelMessage>Loading…</PanelMessage>;
  if (error) return <PanelMessage error>{error}</PanelMessage>;
  if (!data) return null;

  const cards = [
    { label: 'Ringed gulls', value: data.ringedGulls, sub: 'in the ringing register', color: 'text-ink' },
    { label: 'Total sightings', value: data.totalSightings, sub: 're-sightings logged', color: 'text-ink' },
    { label: 'Observers', value: data.observers, sub: 'contributing spotters', color: 'text-teal-deep' },
    {
      label: 'Visitors this week',
      value: data.distinctVisitorsLastWeek,
      sub: 'unique IPs in the last 7 days',
      color: 'text-teal-deep',
    },
    {
      label: 'Sightings this month',
      value: data.sightingsLast30Days,
      sub: 'reported in the last 30 days',
      color: 'text-teal-deep',
    },
  ];

  const points: AdminMapPoint[] = data.recent.map((r) => ({
    id: r.spotId,
    lat: r.latitude,
    lon: r.longitude,
    title: r.ring,
    subtitle: r.placeName,
  }));

  return (
    <div>
      <h1 className="m-0 mb-1 font-serif text-[28px] font-semibold text-ink">Overview</h1>
      <p className="m-0 mb-5 text-[14.5px] text-slate">Ringing scheme activity across the Flat Holm colony.</p>

      <div className="mb-[22px] grid gap-4 [grid-template-columns:repeat(auto-fit,minmax(180px,1fr))]">
        {cards.map((c) => (
          <div key={c.label} className="rounded-[14px] border border-line bg-cream px-5 py-[18px] shadow-[0_4px_14px_rgba(20,38,47,0.05)]">
            <div className="text-[11.5px] font-semibold uppercase tracking-[0.1em] text-sand">{c.label}</div>
            <div className={`mt-1 font-serif text-[34px] font-semibold ${c.color}`}>{c.value}</div>
            <div className="mt-0.5 text-[12.5px] text-[#6b7a7d]">{c.sub}</div>
          </div>
        ))}
      </div>

      <div className="flex flex-wrap items-stretch gap-[18px]">
        <div className="flex min-w-0 flex-[1_1_380px] flex-col rounded-2xl bg-navy-2 p-3 shadow-[0_6px_22px_rgba(20,38,47,0.12)]">
          <div className="px-2 pb-2.5 pt-1.5 text-[13px] font-semibold text-cream-2">Recent re-sightings</div>
          <div className="min-h-[340px] w-full flex-1 overflow-hidden rounded-[11px]">
            <AdminMap points={points} />
          </div>
        </div>

        <div className="min-w-0 flex-[1_1_340px] rounded-2xl border border-line bg-cream px-5 py-[18px]">
          <div className="mb-3 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">Recent activity</div>
          <div className="flex flex-col">
            {data.recent.map((r) => {
              const clickable = Boolean(r.colourRingCode || r.metalRing || r.ring);
              return (
                <div
                  key={r.spotId}
                  role={clickable ? 'button' : undefined}
                  tabIndex={clickable ? 0 : undefined}
                  onClick={clickable ? () => onOpenSighting(r) : undefined}
                  onKeyDown={
                    clickable
                      ? (ev) => {
                          if (ev.key === 'Enter' || ev.key === ' ') {
                            ev.preventDefault();
                            onOpenSighting(r);
                          }
                        }
                      : undefined
                  }
                  className={`flex items-center gap-3 border-b border-line-3 py-[11px] ${
                    clickable ? 'cursor-pointer hover:bg-[#f7f1e4]' : ''
                  }`}
                >
                  <div className="flex h-[38px] w-[38px] flex-none items-center justify-center rounded-[9px] bg-[#eae0c8] text-center font-mono text-[11px] font-semibold leading-tight text-teal-deep">
                    {r.ring ?? '—'}
                  </div>
                  <div className="min-w-0 flex-1">
                    <div className="text-[14px] font-medium text-ink">{r.placeName ?? 'Unknown location'}</div>
                    <div className="text-[12px] text-[#7a8688]">
                      {r.ring && <span className="font-mono">{r.ring}</span>}
                      {r.ring && r.observer ? ' · ' : ''}
                      {r.observer}
                    </div>
                  </div>
                  <div className="flex-none text-right">
                    <div className="font-mono text-[12.5px] text-slate">{r.dateDisplay}</div>
                  </div>
                </div>
              );
            })}
            {data.recent.length === 0 && (
              <div className="py-3 text-[13px] text-sand">No sightings yet.</div>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}

function PanelMessage({ children, error }: { children: ReactNode; error?: boolean }) {
  return (
    <div
      className={`rounded-[14px] border px-5 py-8 text-center text-[14px] ${
        error ? 'border-[#e0b4a8] bg-[#fbeae5] text-[#9c3a24]' : 'border-line bg-cream text-slate'
      }`}
    >
      {children}
    </div>
  );
}

/** A dismissible banner for a failed row action (delete/toggle/…) — shown
 * above the table instead of replacing it, so one failed action doesn't
 * hide data that already loaded successfully. */
function ActionErrorBanner({ message, onDismiss }: { message: string; onDismiss: () => void }) {
  return (
    <div className="mb-3 flex items-center justify-between gap-3 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-4 py-2.5 text-[13.5px] text-[#9c3a24]">
      <span>{message}</span>
      <button
        onClick={onDismiss}
        aria-label="Dismiss"
        className="flex-none cursor-pointer rounded-full p-0.5 text-[#9c3a24] hover:bg-[#f3d9d0]"
      >
        <CloseIcon width={14} height={14} />
      </button>
    </div>
  );
}

/* ---------------------------- Sightings ---------------------------- */

const SIGHTINGS_PAGE_SIZE = 200;

function Sightings({ onOpenSighting }: { onOpenSighting: (row: SightingRow) => void | Promise<void> }) {
  const [page, setPage] = useState(1);
  const [data, setData] = useState<SightingRow[] | null>(null);
  const [totalCount, setTotalCount] = useState(0);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState('');

  useEffect(() => {
    let active = true;
    setLoading(true);
    api
      .getAdminSightings(page, SIGHTINGS_PAGE_SIZE)
      .then((r) => {
        if (active) {
          setData(r.items);
          setTotalCount(r.totalCount);
          setError('');
        }
      })
      .catch((e) => {
        if (active) setError(e instanceof Error ? e.message : 'Could not load sightings.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [page]);

  // The server already returns this page most-recent-first — search only narrows the current
  // page rather than the whole dataset, which is the tradeoff for not loading every sighting
  // into memory on every admin visit.
  const rows = useMemo(() => {
    const q = search.trim().toLowerCase();
    const items = data ?? [];
    if (!q) return items;
    return items.filter((s) =>
      `${s.ring ?? ''} ${s.placeName ?? ''} ${s.observer ?? ''} ${s.species ?? ''} ${s.notes ?? ''}`
        .toLowerCase()
        .includes(q),
    );
  }, [data, search]);

  const totalPages = Math.max(1, Math.ceil(totalCount / SIGHTINGS_PAGE_SIZE));

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="m-0 font-serif text-[28px] font-semibold text-ink">Sightings</h1>
          <p className="m-0 mt-0.5 text-[14px] text-slate">
            {search.trim()
              ? `${rows.length} matching on this page — page ${page} of ${totalPages} (${totalCount} total)`
              : `${rows.length} of ${totalCount} records shown — page ${page} of ${totalPages}`}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2.5">
          <input
            value={search}
            onChange={(e: ChangeEvent<HTMLInputElement>) => setSearch(e.target.value)}
            placeholder="Search this page: ring, place, observer…"
            className="w-[250px] rounded-[10px] border border-line-2 bg-white px-[13px] py-2.5 text-[14px] text-ink outline-none focus:border-teal"
          />
          <button
            onClick={() => setPage((p) => Math.max(1, p - 1))}
            disabled={page <= 1 || loading}
            className="cursor-pointer rounded-[10px] border border-line-2 bg-white px-3 py-2.5 text-[13px] font-semibold text-ink disabled:cursor-not-allowed disabled:opacity-50"
          >
            Prev
          </button>
          <button
            onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
            disabled={page >= totalPages || loading}
            className="cursor-pointer rounded-[10px] border border-line-2 bg-white px-3 py-2.5 text-[13px] font-semibold text-ink disabled:cursor-not-allowed disabled:opacity-50"
          >
            Next
          </button>
        </div>
      </div>

      {loading ? (
        <PanelMessage>Loading…</PanelMessage>
      ) : error ? (
        <PanelMessage error>{error}</PanelMessage>
      ) : (
        <div className="overflow-hidden rounded-[14px] border border-line bg-cream shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[760px] border-collapse text-[13.5px]">
              <thead>
                <tr className="bg-navy-2 text-[#cfe0e0]">
                  <th className={TH}>Ring</th>
                  <th className={TH}>Species</th>
                  <th className={TH}>Date</th>
                  <th className={TH}>Location</th>
                  <th className={TH}>Observer</th>
                  <th className={TH}>Notes</th>
                  <th className={`${TH} text-right`}>Actions</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((s, i) => {
                  // Matches Overview's own navigability check: onOpenSighting can navigate off
                  // metalRing or colourRingCode even when the display ring is null.
                  const canOpen = Boolean(s.ring || s.metalRing || s.colourRingCode);
                  return (
                  <tr
                    key={s.spotId}
                    className={`border-t border-line-3 ${i % 2 ? 'bg-[#f7f1e4]' : ''}`}
                  >
                    <td className="whitespace-nowrap px-4 py-3 font-mono font-medium text-ink">{s.ring ?? '—'}</td>
                    <td className="whitespace-nowrap px-4 py-3 text-slate">{s.species ?? '—'}</td>
                    <td className="whitespace-nowrap px-4 py-3 font-mono text-slate">{s.dateDisplay}</td>
                    <td className="px-4 py-3 text-ink-2">
                      {s.placeName ?? 'Unknown location'}
                      <div className="font-mono text-[11.5px] text-[#9aa6a8]">
                        {s.latitude.toFixed(3)}, {s.longitude.toFixed(3)}
                      </div>
                    </td>
                    <td className="whitespace-nowrap px-4 py-3 text-slate">{s.observer ?? ''}</td>
                    <td className="max-w-[220px] px-4 py-3 text-ink-2">{s.notes ?? ''}</td>
                    <td className="px-4 py-2.5">
                      <div className="flex justify-end gap-1.5">
                        <button
                          type="button"
                          onClick={() => onOpenSighting(s)}
                          disabled={!canOpen}
                          title={canOpen ? 'View bird record' : 'No ring to look up'}
                          aria-label="View bird record"
                          className={`rounded-lg border px-[9px] py-1.5 ${
                            canOpen
                              ? 'cursor-pointer border-[#bcd3c4] bg-[#eaf3ec] text-[#1c6b4a]'
                              : 'pointer-events-none border-line-2 bg-[#efe8d7] text-[#b0b4b6]'
                          }`}
                        >
                          <EyeIcon />
                        </button>
                        {s.observerEmail && (
                          <a
                            href={`mailto:${s.observerEmail}`}
                            title={`Email ${s.observerEmail}`}
                            aria-label="Email observer"
                            className="cursor-pointer rounded-lg border border-[#bcd3c4] bg-[#eaf3ec] px-[9px] py-1.5 text-[#1c6b4a]"
                          >
                            <MailIcon />
                          </a>
                        )}
                      </div>
                    </td>
                  </tr>
                  );
                })}
                {rows.length === 0 && (
                  <tr>
                    <td colSpan={7} className="px-4 py-6 text-center text-[13px] text-sand">
                      No sightings on this page.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}

/* ---------------------------- Observers ---------------------------- */

function Observers() {
  const [rows, setRows] = useState<Observer[] | null>(null);
  const [error, setError] = useState('');
  const [actionError, setActionError] = useState('');
  const [loading, setLoading] = useState(true);
  const [deleting, setDeleting] = useState<string | null>(null);
  const [search, setSearch] = useState('');

  useEffect(() => {
    let active = true;
    setLoading(true);
    api
      .getAdminObservers()
      .then((r) => {
        if (active) {
          setRows(r);
          setError('');
        }
      })
      .catch((e) => {
        if (active) setError(e instanceof Error ? e.message : 'Could not load observers.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  async function handleDelete(email: string | null) {
    if (!email) return;
    const observer = (rows ?? []).find((o) => o.email === email);
    const sightingCount = observer?.sightings ?? 0;
    // Spells out what this actually does — it isn't just a list entry. It also cancels every
    // ring-sighting subscription for this address and strips it from every one of this
    // observer's past sightings, permanently detaching their contact details from the record.
    const confirmed = window.confirm(
      `Remove ${email}? This also cancels their notification subscriptions and removes their ` +
        `email from ${sightingCount} past sighting${sightingCount === 1 ? '' : 's'}. This can't be undone.`,
    );
    if (!confirmed) return;
    setDeleting(email);
    setActionError('');
    try {
      await api.deleteObserver(email);
      setRows((current) => (current ?? []).filter((o) => o.email !== email));
    } catch (e) {
      setActionError(e instanceof Error ? e.message : 'Could not delete the observer.');
    } finally {
      setDeleting(null);
    }
  }

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    const all = rows ?? [];
    if (!q) return all;
    return all.filter((o) => `${o.name ?? ''} ${o.email ?? ''}`.toLowerCase().includes(q));
  }, [rows, search]);

  return (
    <div>
      <div className="mb-[18px] flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="m-0 mb-1 font-serif text-[28px] font-semibold text-ink">Observers</h1>
          <p className="m-0 text-[14.5px] text-slate">People who have submitted re-sightings to the scheme.</p>
        </div>
        <div className="flex items-center gap-3">
          <input
            value={search}
            onChange={(e: ChangeEvent<HTMLInputElement>) => setSearch(e.target.value)}
            placeholder="Search name, email…"
            className="w-[250px] rounded-[10px] border border-line-2 bg-white px-[13px] py-2.5 text-[14px] text-ink outline-none focus:border-teal"
          />
          <CountBadge value={(rows ?? []).length} label="Observers" />
        </div>
      </div>

      {actionError && (
        <ActionErrorBanner message={actionError} onDismiss={() => setActionError('')} />
      )}

      {loading ? (
        <PanelMessage>Loading…</PanelMessage>
      ) : error ? (
        <PanelMessage error>{error}</PanelMessage>
      ) : (
        <div className="overflow-hidden rounded-[14px] border border-line bg-cream shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
          <table className="w-full border-collapse text-[14px]">
            <thead>
              <tr className="bg-navy-2 text-[#cfe0e0]">
                <th className="px-[18px] py-3 text-left text-[11.5px] font-semibold uppercase tracking-[0.06em]">Observer</th>
                <th className="px-[18px] py-3 text-left text-[11.5px] font-semibold uppercase tracking-[0.06em]">Email</th>
                <th className="px-[18px] py-3 text-right text-[11.5px] font-semibold uppercase tracking-[0.06em]">Sightings</th>
                <th className="px-[18px] py-3 text-right text-[11.5px] font-semibold uppercase tracking-[0.06em]">Last submitted</th>
                <th className="px-[18px] py-3 text-right text-[11.5px] font-semibold uppercase tracking-[0.06em]">Actions</th>
              </tr>
            </thead>
            <tbody>
              {filtered.map((o, i) => (
                // Delete is keyed on email (the only identity DeleteObserverCommand accepts), so
                // rows with one keep a stable identity across re-filtering; a null-email row has
                // no such identity, so it falls back to its position.
                <tr key={o.email ?? `no-email-${i}`} className="border-t border-line-3">
                  <td className="px-[18px] py-[13px] font-medium text-ink">{o.name ?? '—'}</td>
                  <td className="px-[18px] py-[13px] font-mono text-[12.5px] text-[#6b7a7d]">{o.email ?? '—'}</td>
                  <td className="px-[18px] py-[13px] text-right font-mono text-ink">{o.sightings}</td>
                  <td className="px-[18px] py-[13px] text-right font-mono text-slate">{o.lastSubmittedDisplay ?? '—'}</td>
                  <td className="px-[18px] py-2.5">
                    <div className="flex justify-end gap-1.5">
                      <a
                        href={o.email ? `mailto:${o.email}` : undefined}
                        title={o.email ? `Email ${o.email}` : 'No email'}
                        aria-label="Email observer"
                        aria-disabled={!o.email}
                        className={`rounded-lg border px-[9px] py-1.5 ${
                          o.email
                            ? 'cursor-pointer border-[#bcd3c4] bg-[#eaf3ec] text-[#1c6b4a]'
                            : 'pointer-events-none border-line-2 bg-[#efe8d7] text-[#b0b4b6]'
                        }`}
                      >
                        <MailIcon />
                      </a>
                      <button
                        onClick={() => handleDelete(o.email)}
                        disabled={!o.email || deleting === o.email}
                        title="Delete observer"
                        aria-label="Delete observer"
                        className="cursor-pointer rounded-lg border border-[#e6bcb2] bg-[#fdf0ec] px-[9px] py-1.5 text-[#b8371f] disabled:cursor-not-allowed disabled:opacity-50"
                      >
                        <TrashIcon />
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
              {filtered.length === 0 && (
                <tr>
                  <td colSpan={5} className="px-[18px] py-6 text-center text-[13px] text-sand">
                    {search.trim() ? 'No observers match that search.' : 'No observers yet.'}
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

/* ---------------------------- Subscribers -------------------------- */

function Subscribers() {
  const [rows, setRows] = useState<Subscriber[] | null>(null);
  const [error, setError] = useState('');
  const [actionError, setActionError] = useState('');
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState('');
  const [pendingIds, setPendingIds] = useState<Set<number>>(new Set());

  useEffect(() => {
    let active = true;
    setLoading(true);
    api
      .getAdminSubscribers()
      .then((r) => {
        if (active) {
          setRows(r);
          setError('');
        }
      })
      .catch((e) => {
        if (active) setError(e instanceof Error ? e.message : 'Could not load subscribers.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  async function toggle(id: number, next: boolean) {
    // Guard per row so a rapid double-click can't fire two overlapping toggles for the same
    // subscriber — if the first request fails after the second already succeeded, its rollback
    // would otherwise leave the UI showing the opposite of the server's actual state.
    if (pendingIds.has(id)) return;
    setPendingIds((current) => new Set(current).add(id));
    setRows((current) => (current ?? []).map((s) => (s.id === id ? { ...s, isActive: next } : s)));
    setActionError('');
    try {
      await api.setSubscriberActive(id, next);
    } catch (e) {
      setRows((current) => (current ?? []).map((s) => (s.id === id ? { ...s, isActive: !next } : s)));
      setActionError(e instanceof Error ? e.message : 'Could not update the subscription.');
    } finally {
      setPendingIds((current) => {
        const next = new Set(current);
        next.delete(id);
        return next;
      });
    }
  }

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    const all = rows ?? [];
    if (!q) return all;
    return all.filter((s) =>
      `${s.ring} ${s.name ?? ''} ${s.email}`.toLowerCase().includes(q),
    );
  }, [rows, search]);

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="m-0 font-serif text-[28px] font-semibold text-ink">Subscribers</h1>
          <p className="m-0 mt-0.5 text-[14px] text-slate">
            People who get an email when a new sighting is logged for a gull they left their email on.
            Disable a row to stop those emails.
          </p>
        </div>
        <div className="flex items-center gap-3">
          <input
            value={search}
            onChange={(e: ChangeEvent<HTMLInputElement>) => setSearch(e.target.value)}
            placeholder="Search ring, name, email…"
            className="w-[250px] rounded-[10px] border border-line-2 bg-white px-[13px] py-2.5 text-[14px] text-ink outline-none focus:border-teal"
          />
          <CountBadge value={(rows ?? []).length} label="Subscribers" />
        </div>
      </div>

      {actionError && (
        <ActionErrorBanner message={actionError} onDismiss={() => setActionError('')} />
      )}

      {loading ? (
        <PanelMessage>Loading…</PanelMessage>
      ) : error ? (
        <PanelMessage error>{error}</PanelMessage>
      ) : (
        <div className="overflow-hidden rounded-[14px] border border-line bg-cream shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[720px] border-collapse text-[13.5px]">
              <thead>
                <tr className="bg-navy-2 text-[#cfe0e0]">
                  <th className={TH}>Gull</th>
                  <th className={TH}>Name</th>
                  <th className={TH}>Email</th>
                  <th className={TH}>Subscribed</th>
                  <th className={`${TH} text-center`}>Status</th>
                </tr>
              </thead>
              <tbody>
                {filtered.map((s, i) => (
                  <tr key={s.id} className={`border-t border-line-3 ${i % 2 ? 'bg-[#f7f1e4]' : ''}`}>
                    <td className="whitespace-nowrap px-4 py-3 font-mono font-medium text-ink">{s.ring}</td>
                    <td className="whitespace-nowrap px-4 py-3 text-slate">{s.name ?? '—'}</td>
                    <td className="whitespace-nowrap px-4 py-3 font-mono text-[12.5px] text-[#6b7a7d]">{s.email}</td>
                    <td className="whitespace-nowrap px-4 py-3 font-mono text-slate">{s.createdDisplay}</td>
                    <td className="px-4 py-2.5 text-center">
                      <button
                        onClick={() => toggle(s.id, !s.isActive)}
                        disabled={pendingIds.has(s.id)}
                        title={s.isActive ? 'Click to disable notifications' : 'Click to enable notifications'}
                        className={`cursor-pointer rounded-[20px] px-3 py-1 text-[11px] font-bold uppercase tracking-[0.04em] disabled:cursor-not-allowed disabled:opacity-50 ${
                          s.isActive ? 'bg-[#e2f0e8] text-[#1c6b4a]' : 'bg-[#f7ded7] text-[#b8371f]'
                        }`}
                      >
                        {s.isActive ? 'Active' : 'Disabled'}
                      </button>
                    </td>
                  </tr>
                ))}
                {filtered.length === 0 && (
                  <tr>
                    <td colSpan={5} className="px-4 py-6 text-center text-[13px] text-sand">
                      {search.trim() ? 'No subscribers match that search.' : 'No subscribers yet.'}
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}

/* ----------------------------- Visitors ---------------------------- */

type VisitorSortKey = 'ip' | 'country' | 'city' | 'when' | 'mobile' | 'sighting' | 'photo' | 'email';

const VISITOR_COLUMNS: { key: VisitorSortKey; label: string }[] = [
  { key: 'ip', label: 'IP address' },
  { key: 'country', label: 'Country' },
  { key: 'city', label: 'City' },
  { key: 'when', label: 'When' },
  { key: 'mobile', label: 'Mobile' },
  { key: 'sighting', label: 'Sighting' },
  { key: 'photo', label: 'Photo' },
  { key: 'email', label: 'Email' },
];

function visitorValue(v: VisitorRow, key: VisitorSortKey): string | boolean {
  switch (key) {
    case 'ip':
      return v.ip ?? '';
    case 'country':
      return v.country ?? '';
    case 'city':
      return v.city ?? '';
    case 'when':
      return v.sortKey;
    case 'mobile':
      return v.isMobile;
    case 'sighting':
      return v.isDataSubmitted;
    case 'photo':
      return v.isPhotoSubmitted;
    case 'email':
      return v.isEmailSubmitted;
  }
}

function CountBadge({ value, label }: { value: number; label: string }) {
  return (
    <div className="flex flex-none flex-col items-end rounded-[12px] border border-line bg-cream px-4 py-2.5 shadow-[0_3px_10px_rgba(20,38,47,0.05)]">
      <span className="font-mono text-[24px] font-semibold text-teal-deep">
        {value.toLocaleString('en-GB')}
      </span>
      <span className="text-[10.5px] font-semibold uppercase tracking-[0.08em] text-sand">{label}</span>
    </div>
  );
}

function YesNo({ value }: { value: boolean }) {
  return (
    <span
      className={`rounded-[20px] px-[9px] py-[3px] text-[11px] font-semibold uppercase tracking-[0.04em] ${
        value ? 'bg-[#e2f0e8] text-[#1c6b4a]' : 'bg-[#efe8d7] text-[#9aa0a2]'
      }`}
    >
      {value ? 'Yes' : 'No'}
    </span>
  );
}

function Visitors() {
  const [rows, setRows] = useState<VisitorRow[] | null>(null);
  const [total, setTotal] = useState(0);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    setLoading(true);
    api
      .getAdminVisitors()
      .then((r) => {
        if (active) {
          setRows(r.visitors);
          setTotal(r.total);
          setError('');
        }
      })
      .catch((e) => {
        if (active) setError(e instanceof Error ? e.message : 'Could not load visitors.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  const [sort, setSort] = useState<{ key: VisitorSortKey; dir: 'asc' | 'desc' }>({
    key: 'when',
    dir: 'desc',
  });

  const toggleSort = (key: VisitorSortKey) =>
    setSort((s) => (s.key === key ? { key, dir: s.dir === 'asc' ? 'desc' : 'asc' } : { key, dir: 'asc' }));

  const sorted = useMemo(() => {
    const arr = [...(rows ?? [])];
    arr.sort((a, b) => {
      const av = visitorValue(a, sort.key);
      const bv = visitorValue(b, sort.key);
      let cmp: number;
      if (typeof av === 'boolean' && typeof bv === 'boolean') {
        cmp = av === bv ? 0 : av ? 1 : -1;
      } else {
        cmp = String(av).localeCompare(String(bv), undefined, { numeric: true });
      }
      return sort.dir === 'asc' ? cmp : -cmp;
    });
    return arr;
  }, [rows, sort]);

  return (
    <div>
      <div className="mb-[18px] flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="m-0 mb-1 font-serif text-[28px] font-semibold text-ink">Visitors</h1>
          <p className="m-0 text-[14.5px] text-slate">
            People who have opened the public site, with the location derived from their IP address.
            Click a column header to sort.
            {rows && rows.length < total && (
              <> Showing the latest {rows.length.toLocaleString('en-GB')} of {total.toLocaleString('en-GB')} — sorting only applies within this page.</>
            )}
          </p>
        </div>
        <CountBadge value={total} label="IP records" />
      </div>

      {loading ? (
        <PanelMessage>Loading…</PanelMessage>
      ) : error ? (
        <PanelMessage error>{error}</PanelMessage>
      ) : (
        <div className="overflow-hidden rounded-[14px] border border-line bg-cream shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[860px] border-collapse text-[13.5px]">
              <thead>
                <tr className="bg-navy-2 text-[#cfe0e0]">
                  {VISITOR_COLUMNS.map((c) => (
                    <th
                      key={c.key}
                      aria-sort={sort.key === c.key ? (sort.dir === 'asc' ? 'ascending' : 'descending') : 'none'}
                      className="p-0 text-left text-[11.5px] font-semibold"
                    >
                      <button
                        type="button"
                        onClick={() => toggleSort(c.key)}
                        className={`${TH} inline-flex w-full cursor-pointer items-center gap-1 hover:text-cream-2`}
                      >
                        {c.label}
                        <span aria-hidden="true" className="text-[9px] text-rust">
                          {sort.key === c.key ? (sort.dir === 'asc' ? '▲' : '▼') : ''}
                        </span>
                      </button>
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {sorted.map((v, i) => (
                  <tr key={v.id} className={`border-t border-line-3 ${i % 2 ? 'bg-[#f7f1e4]' : ''}`}>
                    <td className="whitespace-nowrap px-4 py-3 font-mono text-ink">{v.ip ?? '—'}</td>
                    <td className="whitespace-nowrap px-4 py-3 text-slate">{v.country ?? '—'}</td>
                    <td className="whitespace-nowrap px-4 py-3 text-slate">{v.city ?? '—'}</td>
                    <td className="whitespace-nowrap px-4 py-3 font-mono text-slate">{v.dateDisplay}</td>
                    <td className="px-4 py-3"><YesNo value={v.isMobile} /></td>
                    <td className="px-4 py-3"><YesNo value={v.isDataSubmitted} /></td>
                    <td className="px-4 py-3"><YesNo value={v.isPhotoSubmitted} /></td>
                    <td className="px-4 py-3"><YesNo value={v.isEmailSubmitted} /></td>
                  </tr>
                ))}
                {rows && rows.length === 0 && (
                  <tr>
                    <td colSpan={8} className="px-4 py-6 text-center text-[13px] text-sand">
                      No visitors recorded yet.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}

/* ------------------------------ Import ----------------------------- */

function Import() {
  const [mode, setMode] = useState<api.ImportKind>('gulls');

  return (
    <div className="max-w-[900px]">
      <h1 className="m-0 mb-1 font-serif text-[28px] font-semibold text-ink">Import</h1>
      <p className="m-0 mb-5 text-[14.5px] text-slate">
        Bulk-load data from an Excel (.xlsx) or CSV file. Columns the app can’t recognise are left
        for you to map before importing.
      </p>

      <div className="mb-5 inline-flex overflow-hidden rounded-[10px] border border-line-2">
        {(
          [
            ['gulls', 'Import gulls'],
            ['spotlogs', 'Import sightings'],
          ] as const
        ).map(([key, label]) => (
          <button
            key={key}
            type="button"
            onClick={() => setMode(key)}
            className={`cursor-pointer px-4 py-2 text-[13.5px] font-semibold ${
              mode === key ? 'bg-teal text-white' : 'bg-white text-ink hover:bg-cream-3'
            }`}
          >
            {label}
          </button>
        ))}
      </div>

      {mode === 'gulls' ? (
        <ImportFlow
          key="gulls"
          kind="gulls"
          description="Upload a file of ringed gulls to add to the ringing register."
          fileHint="Choose a .xlsx or .csv file"
          rowNoun="gulls"
          skippedHint="Skipped rows had no metal ring or already exist in the register."
          analyse={api.importPreview}
          commit={api.importCommit}
        />
      ) : (
        <ImportFlow
          key="spotlogs"
          kind="spotlogs"
          description="Upload a file of sightings — each row is matched to a gull by its colour ring."
          fileHint="Choose a .xlsx or .csv file"
          rowNoun="sightings"
          skippedHint="Skipped rows had a colour ring that couldn’t be matched to a gull, or invalid data."
          analyse={api.importSpotlogsPreview}
          commit={api.importSpotlogsCommit}
        />
      )}
    </div>
  );
}

interface ImportFlowProps {
  kind: api.ImportKind;
  description: string;
  fileHint: string;
  rowNoun: string;
  skippedHint: string;
  analyse: (file: File) => Promise<ImportPreview>;
  commit: (file: File, mapping: Record<string, string>) => Promise<ImportResult>;
}

function ImportFlow({ kind, description, fileHint, rowNoun, skippedHint, analyse, commit }: ImportFlowProps) {
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<ImportPreview | null>(null);
  const [mapping, setMapping] = useState<Record<string, string>>({});
  const [analysing, setAnalysing] = useState(false);
  const [importing, setImporting] = useState(false);
  const [error, setError] = useState('');
  const [result, setResult] = useState<ImportResult | null>(null);
  const [templateFormat, setTemplateFormat] = useState<'csv' | 'xlsx'>('xlsx');
  const [downloadingTemplate, setDownloadingTemplate] = useState(false);

  // Bumped on every file pick — guards runAnalyse the same way selectBird's requestId guards
  // DataManipulation's spotlogs fetch: without it, picking a second (smaller/wrong) file while
  // the first is still analysing could let the first file's stale response populate the preview
  // and mapping under the second file's name, right before "Import N rows" commits it.
  const fileRequestId = useRef(0);

  function reset() {
    setPreview(null);
    setMapping({});
    setResult(null);
    setError('');
  }

  function onFile(e: ChangeEvent<HTMLInputElement>) {
    const f = e.target.files?.[0] ?? null;
    e.target.value = ''; // lets the same file be picked again later (e.g. after fixing it on disk)
    fileRequestId.current += 1;
    setFile(f);
    reset();
    // Picking a new file invalidates any analyse still in flight for the old one — its own
    // finally block will see the mismatched request id and skip clearing this itself, so the
    // button would otherwise stay stuck on "Analysing…" until the admin re-clicked it.
    setAnalysing(false);
  }

  async function runAnalyse() {
    if (!file) return;
    const requestId = fileRequestId.current;
    setAnalysing(true);
    setError('');
    setResult(null);
    try {
      const p = await analyse(file);
      if (fileRequestId.current !== requestId) return;
      setPreview(p);
      const initial: Record<string, string> = {};
      p.fields.forEach((f) => {
        initial[f.key] = f.detectedColumn ?? '';
      });
      setMapping(initial);
    } catch (e) {
      if (fileRequestId.current !== requestId) return;
      setError(e instanceof Error ? e.message : 'Could not read the file.');
    } finally {
      if (fileRequestId.current === requestId) {
        setAnalysing(false);
      }
    }
  }

  const missingColumns = preview?.fields.filter((f) => !f.detectedColumn) ?? [];

  const requiredMissing =
    preview?.fields.some((f) => f.required && !mapping[f.key]) ?? true;

  async function runImport() {
    if (!file || requiredMissing) return;
    const requestId = fileRequestId.current;
    setImporting(true);
    setError('');
    try {
      const cleaned: Record<string, string> = {};
      Object.entries(mapping).forEach(([k, v]) => {
        if (v) cleaned[k] = v;
      });
      const r = await commit(file, cleaned);
      if (fileRequestId.current !== requestId) return;
      setResult(r);
      // Clear the preview/mapping/file so the "Import N rows" button and its now-stale preview
      // disappear once the import has actually happened — otherwise a second click re-submits
      // the same file and duplicates every row (the backend doesn't dedupe already-imported rows).
      setPreview(null);
      setMapping({});
      setFile(null);
    } catch (e) {
      if (fileRequestId.current !== requestId) return;
      // A 4xx ApiError means the request reached the server and was cleanly rejected (e.g. a
      // validation error) before anything was committed — the preview stays and the admin can
      // fix the mapping and retry with the same "Import N rows" click. Everything else (a
      // network drop, a proxy timeout, or a 5xx from a crash mid-import) means the outcome is
      // unknown — the import may well have gone through server-side before the response was
      // lost. Clearing the file here removes the one-click re-submit that would otherwise
      // duplicate every row if it had.
      if (e instanceof api.ApiError && e.status < 500) {
        setError(e.message);
      } else {
        setError(
          (e instanceof Error ? e.message : 'The import failed.') +
            ' The import may have already gone through — check the data before trying again.',
        );
        setPreview(null);
        setMapping({});
        setFile(null);
      }
    } finally {
      if (fileRequestId.current === requestId) {
        setImporting(false);
      }
    }
  }

  async function downloadTemplate() {
    setDownloadingTemplate(true);
    setError('');
    try {
      await api.downloadImportTemplate(kind, templateFormat);
    } catch (e) {
      // ApiError extends Error, so leading with `e.message` would surface the raw
      // "Request failed (404)." fallback from toApiError — meaningless to an admin. Lead with
      // what actually went wrong and keep the technical detail as a parenthetical.
      const detail = e instanceof Error ? ` (${e.message})` : '';
      setError(`Could not download the template.${detail}`);
    } finally {
      setDownloadingTemplate(false);
    }
  }

  return (
    <div>
      <p className="m-0 mb-4 text-[14px] text-slate">{description}</p>

      <div className="mb-5 flex flex-wrap items-center gap-2 rounded-2xl border border-line bg-cream px-5 py-3.5 shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
        <span className="text-[13px] text-sand">Not sure what columns to use?</span>
        <select
          value={templateFormat}
          onChange={(e) => setTemplateFormat(e.target.value as 'csv' | 'xlsx')}
          className="rounded-[8px] border border-line-2 bg-white px-2.5 py-1.5 text-[13px] text-ink outline-none focus:border-teal"
        >
          <option value="xlsx">Excel</option>
          <option value="csv">CSV</option>
        </select>
        <button
          type="button"
          onClick={downloadTemplate}
          disabled={downloadingTemplate}
          className="cursor-pointer rounded-[8px] border border-line-2 bg-white px-3 py-1.5 text-[13px] font-semibold text-ink hover:bg-cream-3 disabled:cursor-not-allowed disabled:opacity-50"
        >
          {downloadingTemplate ? 'Preparing…' : 'Download template'}
        </button>
      </div>

      <div className="mb-5 rounded-2xl border border-line bg-cream p-6 shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
        <div className="flex flex-wrap items-center gap-3">
          <label
            className={`flex items-center gap-[11px] rounded-[10px] border border-dashed border-[#cbbb99] bg-cream-3 px-3.5 py-3 text-[13.5px] text-[#6b7a7d] ${
              analysing || importing ? 'cursor-not-allowed opacity-60' : 'cursor-pointer'
            }`}
          >
            <FileDownIcon />
            <span>{file ? file.name : fileHint}</span>
            <input
              type="file"
              accept=".xlsx,.xlsm,.csv"
              onChange={onFile}
              disabled={analysing || importing}
              className="hidden"
            />
          </label>
          <button
            onClick={runAnalyse}
            disabled={!file || analysing}
            className="cursor-pointer rounded-[10px] border border-teal bg-teal px-5 py-2.5 text-[14px] font-semibold text-white disabled:cursor-not-allowed disabled:opacity-50"
          >
            {analysing ? 'Analysing…' : 'Analyse file'}
          </button>
        </div>
        {error && (
          <div className="mt-3 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]">
            {error}
          </div>
        )}
      </div>

      {preview && missingColumns.length > 0 && (
        <div className="mb-5 rounded-2xl border border-[#e6cfa8] bg-[#fbf1dc] px-5 py-4 text-[#8a6d2f]">
          <div className="mb-1 text-[13.5px] font-bold">Some columns weren’t found in your file</div>
          <p className="m-0 mb-2 text-[13px]">
            Rename the columns in your document to match, or pick the right column in the mapping
            below. Required fields must be set before importing.
          </p>
          <ul className="m-0 list-disc pl-5 text-[13px]">
            {missingColumns.map((f) => (
              <li key={f.key}>
                <span className="font-semibold">{f.label}</span>
                {f.required && <span className="text-rust"> *</span>} — expected a column named{' '}
                {f.expectedColumns.map((c, i) => (
                  <span key={c}>
                    {i > 0 ? ' or ' : ''}
                    <code className="rounded bg-[#efe1c2] px-1 py-0.5 font-mono text-[12px]">{c}</code>
                  </span>
                ))}
              </li>
            ))}
          </ul>
        </div>
      )}

      {preview && (
        <>
          <div className="mb-5 rounded-2xl border border-line bg-cream p-6 shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
            <div className="mb-1 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">
              Column mapping
            </div>
            <p className="m-0 mb-4 text-[13px] text-sand">
              {preview.rowCount} rows found. Match each field to a column from your file. Fields marked{' '}
              <span className="text-rust">*</span> are required.
            </p>

            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              {preview.fields.map((f) => (
                <div key={f.key}>
                  <label className="mb-1.5 block text-[11.5px] font-bold uppercase tracking-[0.05em] text-slate-2">
                    {f.label} {f.required && <span className="text-rust">*</span>}
                  </label>
                  <select
                    value={mapping[f.key] ?? ''}
                    onChange={(e) => setMapping((m) => ({ ...m, [f.key]: e.target.value }))}
                    className={`w-full rounded-[10px] border bg-white px-[13px] py-2.5 text-[14px] text-ink outline-none focus:border-teal ${
                      f.required && !mapping[f.key] ? 'border-[#e0b4a8]' : 'border-line-2'
                    }`}
                  >
                    <option value="">— Not in file —</option>
                    {preview.columns.map((c) => (
                      <option key={c} value={c}>
                        {c}
                      </option>
                    ))}
                  </select>
                </div>
              ))}
            </div>

            <div className="mt-5 flex items-center gap-3">
              <button
                onClick={runImport}
                disabled={requiredMissing || importing}
                className="cursor-pointer rounded-[10px] border border-rust bg-rust px-6 py-3 text-[14.5px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.26)] disabled:cursor-not-allowed disabled:opacity-50"
              >
                {importing ? 'Importing…' : `Import ${preview.rowCount} rows`}
              </button>
              {requiredMissing && (
                <span className="text-[12.5px] text-sand">Map the required fields to continue.</span>
              )}
            </div>
          </div>

          <div className="overflow-hidden rounded-[14px] border border-line bg-cream shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
            <div className="px-4 pt-3 text-[12px] font-semibold uppercase tracking-[0.05em] text-sand">
              File preview (first {preview.sampleRows.length} rows)
            </div>
            <div className="overflow-x-auto p-3">
              <table className="w-full border-collapse text-[12.5px]">
                <thead>
                  <tr className="bg-navy-2 text-[#cfe0e0]">
                    {preview.columns.map((c) => (
                      <th key={c} className="whitespace-nowrap px-3 py-2 text-left font-semibold">
                        {c}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {preview.sampleRows.map((row, i) => (
                    <tr key={i} className={`border-t border-line-3 ${i % 2 ? 'bg-[#f7f1e4]' : ''}`}>
                      {preview.columns.map((_, j) => (
                        <td key={j} className="whitespace-nowrap px-3 py-1.5 text-ink-2">
                          {row[j] ?? ''}
                        </td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}

      {result && (
        <div className="mt-5 rounded-2xl border border-[#b9d7c5] bg-[#e6f0e9] p-5">
          <div className="text-[15px] font-semibold text-[#1c6b4a]">
            Imported {result.inserted} {rowNoun} · {result.skipped} skipped
          </div>
          {result.skipped > 0 && (
            <div className="mt-1 text-[13px] text-[#3d6b54]">{skippedHint}</div>
          )}
          {result.errors.length > 0 && (
            <ul className="mt-2 list-disc pl-5 text-[13px] text-[#9c3a24]">
              {result.errors.map((er, i) => (
                <li key={i}>
                  Row {er.row}: {er.message}
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </div>
  );
}

/* ---------------------- Data Manipulation --------------------------- */

const DM_LABEL = 'mb-1.5 block text-[11.5px] font-bold uppercase tracking-[0.05em] text-slate-2';
const DM_INPUT =
  'w-full rounded-[10px] border border-line-2 bg-white px-[13px] py-[11px] text-[14px] text-ink outline-none focus:border-teal';

const SPECIES_OPTIONS = ['Lesser Black-backed Gull', 'Herring Gull', 'Great Black-backed Gull'];

interface BirdEditForm {
  sex: string;
  specie: string;
  alive: boolean;
  age: string;
  colourRingPosition: string;
  colourRingCode: string;
  colourRingColour: string;
  latitude: string;
  longitude: string;
  gridRef: string;
  placeName: string;
  ringedDate: string;
}

function toEditForm(bird: AdminBird): BirdEditForm {
  return {
    sex: bird.sex ?? '',
    specie: bird.specie ?? '',
    alive: bird.alive,
    age: bird.age ?? '',
    colourRingPosition: bird.colourRingPosition ?? '',
    colourRingCode: bird.colourRingCode ?? '',
    colourRingColour: bird.colourRingColour ?? '',
    latitude: bird.latitude?.toString() ?? '',
    longitude: bird.longitude?.toString() ?? '',
    gridRef: bird.gridRef ?? '',
    placeName: bird.placeName ?? '',
    ringedDate: bird.ringedDateUtc?.slice(0, 10) ?? '',
  };
}

function blankOrNull(value: string): string | null {
  return value.trim() === '' ? null : value;
}

interface SpotlogEditForm {
  ts: string;
  submissionTs: string;
  latitude: string;
  longitude: string;
  email: string;
  gridRef: string;
  placeName: string;
  age: string;
  notes: string;
  isAlive: boolean;
}

function toSpotlogEditForm(s: AdminSpotlog): SpotlogEditForm {
  return {
    ts: s.ts.slice(0, 10),
    submissionTs: s.submissionTs?.slice(0, 10) ?? '',
    latitude: s.latitude.toString(),
    longitude: s.longitude.toString(),
    email: s.email ?? '',
    gridRef: s.gridRef ?? '',
    placeName: s.placeName ?? '',
    age: s.age ?? '',
    notes: s.notes ?? '',
    isAlive: s.isAlive,
  };
}

function isSpotlogDirty(original: AdminSpotlog, form: SpotlogEditForm | undefined): boolean {
  if (!form) return false;
  const originalForm = toSpotlogEditForm(original);
  return (Object.keys(originalForm) as (keyof SpotlogEditForm)[]).some((key) => originalForm[key] !== form[key]);
}

// The date input only edits the calendar day, but ts/submissionTs are full timestamps — Ts's
// time-of-day is meaningless (public submissions always write midnight), but SubmissionTs is a
// real clock time used as a tie-break for "which sighting is most recent" (see
// SubmitSightingCommandHandler). If the admin didn't actually change the date, round-tripping
// the original timestamp unchanged (instead of always collapsing to midnight) avoids silently
// discarding that time-of-day on every unrelated edit (e.g. just fixing a typo in Notes).
function preserveTimeOfDay(originalIso: string | null, editedDateOnly: string): string {
  return originalIso && originalIso.slice(0, 10) === editedDateOnly ? originalIso : editedDateOnly;
}

// `Number('')` is 0 and `Number('51,3')` (a decimal comma, the default on Spanish keyboards) is
// NaN — neither should ever reach the API silently: a NaN latitude/longitude serializes to
// `null` in JSON and would blank out the coordinate without any error shown, and for the
// spotlog form (where the field is required, not nullable) it becomes a cryptic 400. `null`
// return means "blank" (valid for an optional field); `undefined` means "not a valid number".
function parseCoordinate(value: string): number | null | undefined {
  const trimmed = value.trim();
  if (trimmed === '') return null;
  const parsed = Number(trimmed);
  return Number.isFinite(parsed) ? parsed : undefined;
}

function toSpotlogPayload(
  original: AdminSpotlog,
  form: SpotlogEditForm,
  latitude: number,
  longitude: number,
): api.UpdateAdminSpotlogPayload {
  return {
    ts: preserveTimeOfDay(original.ts, form.ts),
    submissionTs: form.submissionTs.trim() === ''
      ? null
      : preserveTimeOfDay(original.submissionTs, form.submissionTs),
    latitude,
    longitude,
    email: blankOrNull(form.email),
    gridRef: blankOrNull(form.gridRef),
    placeName: blankOrNull(form.placeName),
    age: blankOrNull(form.age),
    notes: blankOrNull(form.notes),
    isAlive: form.isAlive,
  };
}

function DataManipulation({ ringColours }: { ringColours: RingColourOption[] }) {
  const [search, setSearch] = useState('');
  const [searching, setSearching] = useState(false);
  const [searchError, setSearchError] = useState('');
  const [results, setResults] = useState<AdminBird[] | null>(null);
  const [selected, setSelected] = useState<AdminBird | null>(null);
  const [form, setForm] = useState<BirdEditForm | null>(null);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState('');
  const [saved, setSaved] = useState(false);
  const [confirmingRingCodeChange, setConfirmingRingCodeChange] = useState(false);

  const [spotlogs, setSpotlogs] = useState<AdminSpotlog[] | null>(null);
  const [spotlogForms, setSpotlogForms] = useState<Record<number, SpotlogEditForm>>({});
  const [spotlogsLoading, setSpotlogsLoading] = useState(false);
  const [spotlogsError, setSpotlogsError] = useState('');
  const [deleteConfirmId, setDeleteConfirmId] = useState<number | null>(null);
  const [rowDeleting, setRowDeleting] = useState<number | null>(null);
  const [clearingOverride, setClearingOverride] = useState(false);
  const [clearOverrideError, setClearOverrideError] = useState('');

  // Guards against out-of-order responses: clicking a second bird before the first bird's
  // spotlogs finish loading must not let the first (now-stale) response overwrite the table
  // with the wrong bird's — editable — sightings.
  const spotlogsRequestId = useRef(0);

  const selectBird = (bird: AdminBird) => {
    setSelected(bird);
    setForm(toEditForm(bird));
    setSaveError('');
    setSaved(false);
    setConfirmingRingCodeChange(false);
    setSpotlogs(null);
    setSpotlogsError('');
    setDeleteConfirmId(null);
    setClearOverrideError('');

    const requestId = ++spotlogsRequestId.current;
    setSpotlogsLoading(true);
    api
      .listAdminSpotlogs(bird.metalRing)
      .then((rows) => {
        if (spotlogsRequestId.current !== requestId) return;
        setSpotlogs(rows);
        setSpotlogForms(Object.fromEntries(rows.map((r) => [r.spotId, toSpotlogEditForm(r)])));
      })
      .catch((err) => {
        if (spotlogsRequestId.current !== requestId) return;
        setSpotlogsError(err instanceof Error ? err.message : 'Could not load this bird’s sightings.');
      })
      .finally(() => {
        if (spotlogsRequestId.current !== requestId) return;
        setSpotlogsLoading(false);
      });
  };

  const clearAliveOverride = async () => {
    if (!selected) return;
    const requestId = spotlogsRequestId.current;
    setClearingOverride(true);
    setClearOverrideError('');
    try {
      const updated = await api.clearBirdAliveOverride(selected.metalRing);
      if (spotlogsRequestId.current !== requestId) return;
      setSelected(updated);
      setForm((current) => (current ? { ...current, alive: updated.alive } : current));
      setResults((current) => (current ?? []).map((b) => (b.metalRing === updated.metalRing ? updated : b)));
    } catch (err) {
      if (spotlogsRequestId.current !== requestId) return;
      setClearOverrideError(err instanceof Error ? err.message : 'Could not reset this to automatic.');
    } finally {
      // Unconditional, unlike the data writes above: this only gates the local "Resetting…"
      // button state for whichever bird's panel is open right now, not the request that started
      // it — leaving it guarded would strand the button permanently disabled for a newly
      // selected bird if the admin switched away before the original request settled.
      setClearingOverride(false);
    }
  };

  // Every bird-field and sighting-field change routes through one of these two, both of which
  // clear `saved` — without it, "Saved." stayed on screen through subsequent unsaved edits, and
  // an admin could navigate away (which unmounts this component, discarding the draft) believing
  // a change had persisted when it hadn't.
  const updateForm = (patch: Partial<BirdEditForm>) => {
    setForm((current) => (current ? { ...current, ...patch } : current));
    setSaved(false);
  };

  const setSpotlogField = (spotId: number, patch: Partial<SpotlogEditForm>) => {
    setSpotlogForms((current) => ({ ...current, [spotId]: { ...current[spotId], ...patch } }));
    setSaved(false);
  };

  const deleteSpotlog = async (spotId: number) => {
    // Same selection-generation guard as performSave — without it, picking a different bird
    // while a row delete is still in flight could apply its outcome to the newly-selected
    // bird's panel instead of the one it actually belongs to.
    const selectionId = spotlogsRequestId.current;
    const isCurrentSelection = () => spotlogsRequestId.current === selectionId;

    setRowDeleting(spotId);
    setSpotlogsError('');
    try {
      await api.deleteAdminSpotlog(spotId);
      if (isCurrentSelection()) {
        setSpotlogs((current) => (current ?? []).filter((s) => s.spotId !== spotId));
        setSpotlogForms((current) => {
          const next = { ...current };
          delete next[spotId];
          return next;
        });
      }
    } catch (err) {
      if (isCurrentSelection()) {
        setSpotlogsError(err instanceof Error ? err.message : 'Could not delete that sighting.');
      }
    } finally {
      setRowDeleting(null);
      if (isCurrentSelection()) {
        setDeleteConfirmId(null);
      }
    }
  };

  const runSearch = async (e: FormEvent) => {
    e.preventDefault();
    const q = search.trim();
    if (q.length < 2) {
      setSearchError('Enter at least 2 characters.');
      return;
    }
    setSearching(true);
    setSearchError('');
    setSelected(null);
    setForm(null);
    try {
      const birds = await api.searchAdminBirds(q);
      setResults(birds);
      if (birds.length === 1) {
        selectBird(birds[0]);
      } else if (birds.length === 0) {
        setSearchError('No bird found for that ring.');
      }
    } catch (err) {
      setResults(null);
      setSearchError(err instanceof Error ? err.message : 'Search failed. Please try again.');
    } finally {
      setSearching(false);
    }
  };

  // Comparing trimmed/upper-cased against the bird's stored code: the backend normalizes to
  // upper-case on save, so re-saving "f:j64" against a stored "F:J64" is not a real change and
  // shouldn't trigger the confirmation prompt.
  const ringCodeChanged = (): boolean =>
    !!selected && form!.colourRingCode.trim().toUpperCase() !== (selected.colourRingCode ?? '').toUpperCase();

  const save = () => {
    if (!selected || !form) return;
    if (ringCodeChanged() && !confirmingRingCodeChange) {
      setConfirmingRingCodeChange(true);
      return;
    }
    void performSave();
  };

  const performSave = async () => {
    if (!selected || !form) return;
    // Bumped by selectBird every time the admin picks a different bird — captured here so every
    // state write below can check whether the panel is still showing the bird this save is for.
    // The results list, search form and every field are also disabled while saving (see the JSX
    // below), so in normal use this can't actually change mid-save; it's a second line of defence
    // against any path that could still change the selection (e.g. a search that resolves to a
    // single match while a previous save is still in flight).
    const selectionId = spotlogsRequestId.current;
    const isCurrentSelection = () => spotlogsRequestId.current === selectionId;

    setSaveError('');
    setSpotlogsError('');
    setSaved(false);
    setConfirmingRingCodeChange(false);

    const birdLatitude = parseCoordinate(form.latitude);
    const birdLongitude = parseCoordinate(form.longitude);
    if (birdLatitude === undefined || birdLongitude === undefined) {
      setSaveError('Latitude and longitude must be valid numbers, or left blank.');
      return;
    }

    const dirtyRows = (spotlogs ?? []).filter((s) => isSpotlogDirty(s, spotlogForms[s.spotId]));
    const dirtyCoordinates = new Map<number, { latitude: number; longitude: number }>();
    for (const row of dirtyRows) {
      const rowForm = spotlogForms[row.spotId];
      const latitude = parseCoordinate(rowForm.latitude);
      const longitude = parseCoordinate(rowForm.longitude);
      if (latitude === undefined || longitude === undefined || latitude === null || longitude === null) {
        setSpotlogsError('Every sighting needs a valid latitude and longitude before saving.');
        return;
      }
      dirtyCoordinates.set(row.spotId, { latitude, longitude });
    }

    setSaving(true);
    try {
      const updated = await api.updateAdminBird(selected.metalRing, {
        sex: blankOrNull(form.sex),
        specie: blankOrNull(form.specie),
        alive: form.alive,
        age: blankOrNull(form.age),
        colourRingPosition: blankOrNull(form.colourRingPosition),
        colourRingCode: blankOrNull(form.colourRingCode),
        colourRingColour: blankOrNull(form.colourRingColour),
        latitude: birdLatitude,
        longitude: birdLongitude,
        gridRef: blankOrNull(form.gridRef),
        placeName: blankOrNull(form.placeName),
        ringedDateUtc: form.ringedDate.trim() === '' ? null : preserveTimeOfDay(selected.ringedDateUtc, form.ringedDate),
      });

      if (isCurrentSelection()) {
        setSelected(updated);
        setForm(toEditForm(updated));
        // Keep the picked-from list in sync so re-opening it (or searching again) doesn't show
        // stale values for the row just saved.
        setResults((current) => (current ?? []).map((b) => (b.metalRing === updated.metalRing ? updated : b)));
      }

      let anySpotlogFailed = false;
      if (dirtyRows.length > 0) {
        // allSettled rather than all: the bird itself has already saved by this point, so a
        // rejected sighting update must not be reported as if nothing saved, and the sightings
        // that did succeed must be reflected rather than left showing pre-save values next to a
        // "Saved." that then never appears because the whole batch looks failed.
        const settled = await Promise.allSettled(
          dirtyRows.map((row) => {
            const coords = dirtyCoordinates.get(row.spotId)!;
            return api.updateAdminSpotlog(
              row.spotId,
              toSpotlogPayload(row, spotlogForms[row.spotId], coords.latitude, coords.longitude),
            );
          }),
        );
        const savedRows = settled
          .filter((r): r is PromiseFulfilledResult<AdminSpotlog> => r.status === 'fulfilled')
          .map((r) => r.value);
        const failedDates = dirtyRows
          .filter((_, i) => settled[i].status === 'rejected')
          .map((row) => row.sightedDateDisplay);
        const firstFailureReason = settled.find(
          (r): r is PromiseRejectedResult => r.status === 'rejected',
        )?.reason;
        anySpotlogFailed = failedDates.length > 0;

        if (isCurrentSelection()) {
          setSpotlogs((current) =>
            (current ?? []).map((s) => savedRows.find((r) => r.spotId === s.spotId) ?? s));
          setSpotlogForms((current) => {
            const next = { ...current };
            for (const row of savedRows) next[row.spotId] = toSpotlogEditForm(row);
            return next;
          });

          if (failedDates.length > 0) {
            const reasonText = firstFailureReason instanceof Error ? firstFailureReason.message : null;
            setSpotlogsError(
              `The bird record saved, but the sighting${failedDates.length === 1 ? '' : 's'} dated ` +
                `${failedDates.join(', ')} could not be — please try saving again.` +
                (reasonText ? ` (${reasonText})` : ''),
            );
          }
        }
      }

      // A partial sighting failure already shows its own message above — showing "Saved." next
      // to it would read as a contradiction.
      if (isCurrentSelection() && !anySpotlogFailed) {
        setSaved(true);
      }
    } catch (err) {
      if (isCurrentSelection()) {
        setSaveError(err instanceof Error ? err.message : 'Could not save the changes.');
      }
    } finally {
      setSaving(false);
    }
  };

  const displayRing = (bird: AdminBird) =>
    [bird.colourRingColour, bird.colourRingCode].filter(Boolean).join(' ') || bird.metalRing;

  return (
    <div>
      <div className="mb-5">
        <h1 className="m-0 mb-1 font-serif text-[28px] font-semibold text-ink">Data Manipulation</h1>
        <p className="m-0 text-[14.5px] text-slate">
          Search for a gull by its metal ring or colour ring code and correct its record — species,
          alive/dead status, age, colour ring code and colour, and the rest of its stored data. The
          metal ring cannot be changed here. Changing the colour ring code needs confirmation: past
          sightings stay linked to this bird, but future submissions and shared links using the old
          code will no longer find it.
        </p>
      </div>

      <form onSubmit={runSearch} className="mb-5 flex flex-wrap items-end gap-3">
        <div className="min-w-[240px] flex-1">
          <label className={DM_LABEL}>Search by metal ring or colour ring code</label>
          <input
            value={search}
            onChange={(e: ChangeEvent<HTMLInputElement>) => setSearch(e.target.value)}
            placeholder="e.g. GBT12345 or F:J64"
            className={`${DM_INPUT} font-mono`}
          />
        </div>
        <button
          type="submit"
          disabled={searching || saving}
          className="cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)] disabled:cursor-not-allowed disabled:opacity-60"
        >
          {searching ? 'Searching…' : 'Search'}
        </button>
      </form>

      {searchError && <ActionErrorBanner message={searchError} onDismiss={() => setSearchError('')} />}

      {results && results.length > 1 && (
        <div className="mb-5 overflow-hidden rounded-[14px] border border-line bg-cream shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
          <div className="border-b border-line-3 px-[18px] py-3 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">
            {results.length} birds match — pick one
          </div>
          <ul className="m-0 flex list-none flex-col p-0">
            {results.map((bird) => (
              <li key={bird.metalRing} className="border-t border-line-3 first:border-t-0">
                <button
                  type="button"
                  onClick={() => selectBird(bird)}
                  disabled={saving || rowDeleting !== null}
                  className={`flex w-full cursor-pointer items-center justify-between gap-3 px-[18px] py-3 text-left hover:bg-[#eae0c8] disabled:cursor-not-allowed disabled:opacity-60 ${
                    selected?.metalRing === bird.metalRing ? 'bg-[#fff6f2]' : ''
                  }`}
                >
                  <span className="font-mono font-medium text-ink">{displayRing(bird)}</span>
                  <span className="font-mono text-[12.5px] text-[#6b7a7d]">{bird.metalRing}</span>
                  <span className="text-[13px] text-slate">{bird.specie ?? '—'}</span>
                  <span
                    className={`rounded-[20px] px-2.5 py-[3px] text-[11px] font-bold uppercase tracking-[0.05em] ${
                      bird.alive ? 'bg-[#e2f0e8] text-[#1c6b4a]' : 'bg-[#f7ded7] text-[#b8371f]'
                    }`}
                  >
                    {bird.alive ? 'Alive' : 'Dead'}
                  </span>
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}

      {selected && form && (
        <div className="max-w-[720px] rounded-2xl border border-line bg-cream p-6 shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
          <div className="mb-5 flex flex-wrap gap-6 border-b border-line-3 pb-4">
            <div>
              <div className="text-[11px] font-semibold uppercase tracking-[0.1em] text-sand">Metal ring</div>
              <div className="mt-[3px] font-mono text-[16px] text-ink">{selected.metalRing}</div>
            </div>
            <div>
              <div className="text-[11px] font-semibold uppercase tracking-[0.1em] text-sand">Colour ring</div>
              <div className="mt-[3px] font-mono text-[16px] text-ink">
                {[form.colourRingColour, form.colourRingCode].filter(Boolean).join(' ') || selected.metalRing}
              </div>
            </div>
          </div>

          <div className="grid grid-cols-1 gap-[15px] sm:grid-cols-2">
            <div>
              <label className={DM_LABEL}>Species</label>
              <select
                value={form.specie}
                onChange={(e) => updateForm({ specie: e.target.value })}
                disabled={saving}
                className={DM_INPUT}
              >
                <option value="">—</option>
                {SPECIES_OPTIONS.map((s) => (
                  <option key={s} value={s}>{s}</option>
                ))}
                {form.specie && !SPECIES_OPTIONS.includes(form.specie) && (
                  <option value={form.specie}>{form.specie}</option>
                )}
              </select>
            </div>
            <div>
              <label className={DM_LABEL}>Status</label>
              <select
                value={form.alive ? 'alive' : 'dead'}
                onChange={(e) => updateForm({ alive: e.target.value === 'alive' })}
                disabled={saving}
                className={DM_INPUT}
              >
                <option value="alive">Alive</option>
                <option value="dead">Dead</option>
              </select>
              {selected.aliveManualOverride && (
                <div className="mt-1.5 flex flex-wrap items-center gap-2 text-[12.5px] text-slate">
                  <span className="rounded-full bg-[#fff0e6] px-2 py-0.5 font-semibold text-rust">
                    Manually set{selected.aliveOverrideSetUtc ? ` on ${new Date(selected.aliveOverrideSetUtc).toLocaleDateString()}` : ''}
                  </span>
                  <button
                    type="button"
                    onClick={clearAliveOverride}
                    disabled={clearingOverride || saving}
                    className="cursor-pointer border-none bg-transparent p-0 font-semibold text-rust underline disabled:cursor-not-allowed disabled:opacity-60"
                  >
                    {clearingOverride ? 'Resetting…' : 'Reset to automatic'}
                  </button>
                </div>
              )}
              {!selected.aliveManualOverride && (
                <p className="mt-1.5 text-[12px] text-slate">
                  Derived automatically from this bird's most recent sighting.
                </p>
              )}
              {clearOverrideError && (
                <p className="mt-1.5 text-[12px] text-rust">{clearOverrideError}</p>
              )}
            </div>
            <div>
              <label className={DM_LABEL}>Sex</label>
              <input
                value={form.sex}
                onChange={(e) => updateForm({ sex: e.target.value })}
                disabled={saving}
                className={DM_INPUT}
              />
            </div>
            <div>
              <label className={DM_LABEL}>Age</label>
              <input
                value={form.age}
                onChange={(e) => updateForm({ age: e.target.value })}
                disabled={saving}
                className={DM_INPUT}
              />
            </div>
            <div>
              <label className={DM_LABEL}>Ring position</label>
              <input
                value={form.colourRingPosition}
                onChange={(e) => updateForm({ colourRingPosition: e.target.value })}
                disabled={saving}
                className={DM_INPUT}
              />
            </div>
            <div>
              <label className={DM_LABEL}>Colour ring code</label>
              <input
                value={form.colourRingCode}
                onChange={(e) => updateForm({ colourRingCode: e.target.value.toUpperCase() })}
                disabled={saving}
                placeholder="e.g. F:J64, F:654 or 6JK"
                className={`${DM_INPUT} font-mono`}
              />
            </div>
            <div>
              <label className={DM_LABEL}>Colour ring colour</label>
              <select
                value={form.colourRingColour}
                onChange={(e) => updateForm({ colourRingColour: e.target.value })}
                disabled={saving}
                className={DM_INPUT}
              >
                <option value="">—</option>
                {ringColours.map((c) => (
                  <option key={c.name} value={c.name}>{c.name}</option>
                ))}
                {form.colourRingColour && !ringColours.some((c) => c.name === form.colourRingColour) && (
                  <option value={form.colourRingColour}>{form.colourRingColour}</option>
                )}
              </select>
            </div>
            <div>
              <label className={DM_LABEL}>Ringed date</label>
              <input
                type="date"
                value={form.ringedDate}
                onChange={(e) => updateForm({ ringedDate: e.target.value })}
                disabled={saving}
                className={DM_INPUT}
              />
            </div>
            <div>
              <label className={DM_LABEL}>Latitude</label>
              <input
                value={form.latitude}
                onChange={(e) => updateForm({ latitude: e.target.value })}
                disabled={saving}
                placeholder="e.g. 51.377602"
                className={`${DM_INPUT} font-mono`}
              />
            </div>
            <div>
              <label className={DM_LABEL}>Longitude</label>
              <input
                value={form.longitude}
                onChange={(e) => updateForm({ longitude: e.target.value })}
                disabled={saving}
                placeholder="e.g. -3.120979"
                className={`${DM_INPUT} font-mono`}
              />
            </div>
            <div>
              <label className={DM_LABEL}>Grid reference</label>
              <input
                value={form.gridRef}
                onChange={(e) => updateForm({ gridRef: e.target.value })}
                disabled={saving}
                className={`${DM_INPUT} font-mono`}
              />
            </div>
            <div>
              <label className={DM_LABEL}>Place name</label>
              <input
                value={form.placeName}
                onChange={(e) => updateForm({ placeName: e.target.value })}
                disabled={saving}
                className={DM_INPUT}
              />
            </div>
          </div>

          {saveError && (
            <div className="mt-4">
              <ActionErrorBanner message={saveError} onDismiss={() => setSaveError('')} />
            </div>
          )}

          {confirmingRingCodeChange && (
            <div className="mt-4 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-4 py-3">
              <p className="m-0 text-[13.5px] font-medium text-[#9c3a24]">
                Change the colour ring code from{' '}
                <span className="font-mono">{selected.colourRingCode || '—'}</span> to{' '}
                <span className="font-mono">{form.colourRingCode || '—'}</span>?
              </p>
              <p className="m-0 mt-1 text-[12.5px] text-[#9c3a24]">
                This bird’s past sightings stay linked, but future public submissions or shared links
                using the old code will no longer find it.
              </p>
            </div>
          )}

          <div className="mt-5 flex items-center gap-3 border-t border-line-3 pt-4">
            {confirmingRingCodeChange ? (
              <>
                <button
                  type="button"
                  onClick={save}
                  disabled={saving}
                  className="cursor-pointer rounded-[10px] border border-rust bg-rust px-6 py-2.5 text-[14px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.26)] disabled:cursor-not-allowed disabled:opacity-50"
                >
                  {saving ? 'Saving…' : 'Confirm'}
                </button>
                <button
                  type="button"
                  onClick={() => setConfirmingRingCodeChange(false)}
                  disabled={saving}
                  className="cursor-pointer rounded-[10px] border border-line-2 bg-white px-6 py-2.5 text-[14px] font-medium text-ink disabled:cursor-not-allowed disabled:opacity-50"
                >
                  Cancel
                </button>
              </>
            ) : (
              <button
                type="button"
                onClick={save}
                disabled={saving}
                className="cursor-pointer rounded-[10px] border border-rust bg-rust px-6 py-2.5 text-[14px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.26)] disabled:cursor-not-allowed disabled:opacity-50"
              >
                {saving ? 'Saving…' : 'Save changes'}
              </button>
            )}
            {saved && !saveError && (
              <span className="text-[13px] font-medium text-[#1c6b4a]">Saved.</span>
            )}
          </div>
        </div>
      )}

      {selected && (
        <div className="mt-6 w-full overflow-hidden rounded-2xl border border-line bg-cream shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
          <div className="flex items-center justify-between gap-3 border-b border-line-3 px-6 py-4">
            <div>
              <div className="text-[15px] font-semibold text-ink">Sightings</div>
              <p className="m-0 mt-0.5 text-[13px] text-slate">
                Every logged sighting for this bird. Edit a field directly, then use “Save changes”
                above to persist it. Deleting a row also removes any photos attached to it.
              </p>
            </div>
            {spotlogs && <CountBadge value={spotlogs.length} label="Sightings" />}
          </div>

          {spotlogsError && (
            <div className="px-6 pt-4">
              <ActionErrorBanner message={spotlogsError} onDismiss={() => setSpotlogsError('')} />
            </div>
          )}

          {spotlogsLoading && <PanelMessage>Loading sightings…</PanelMessage>}

          {!spotlogsLoading && spotlogs && spotlogs.length === 0 && (
            <PanelMessage>No sightings recorded for this bird.</PanelMessage>
          )}

          {!spotlogsLoading && spotlogs && spotlogs.length > 0 && (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[1000px] border-collapse text-[13.5px]">
                <thead>
                  <tr className="border-b border-line-3 text-slate-2">
                    <th className={TH} />
                    <th className={TH}>Date</th>
                    <th className={TH}>Status</th>
                    <th className={TH}>Latitude</th>
                    <th className={TH}>Longitude</th>
                    <th className={TH}>Place</th>
                    <th className={TH}>Grid ref</th>
                    <th className={TH}>Email</th>
                    <th className={TH}>Age</th>
                    <th className={TH}>Notes</th>
                    <th className={TH}>Photos</th>
                  </tr>
                </thead>
                <tbody>
                  {spotlogs.map((s) => {
                    const rowForm = spotlogForms[s.spotId];
                    if (!rowForm) return null;
                    const confirming = deleteConfirmId === s.spotId;
                    const busy = rowDeleting === s.spotId;
                    return (
                      <tr key={s.spotId} className="border-b border-line-3 align-top last:border-b-0">
                        <td className="px-3 py-2.5">
                          {!confirming ? (
                            <button
                              type="button"
                              onClick={() => setDeleteConfirmId(s.spotId)}
                              disabled={saving}
                              aria-label="Delete sighting"
                              className="cursor-pointer rounded-[8px] p-1.5 text-[#9c3a24] hover:bg-[#fbeae5] disabled:cursor-not-allowed disabled:opacity-50"
                            >
                              <TrashIcon />
                            </button>
                          ) : (
                            <div className="flex min-w-[190px] flex-col gap-1.5">
                              <span className="text-[12px] text-[#9c3a24]">
                                {s.photoCount > 0
                                  ? `Delete this sighting and its ${s.photoCount} photo${s.photoCount === 1 ? '' : 's'}?`
                                  : 'Delete this sighting?'}
                              </span>
                              <div className="flex gap-2">
                                <button
                                  type="button"
                                  onClick={() => deleteSpotlog(s.spotId)}
                                  disabled={busy || saving}
                                  className="cursor-pointer rounded-[8px] border border-rust bg-rust px-3 py-1 text-[12.5px] font-semibold text-white disabled:cursor-not-allowed disabled:opacity-50"
                                >
                                  {busy ? 'Deleting…' : 'Confirm'}
                                </button>
                                <button
                                  type="button"
                                  onClick={() => setDeleteConfirmId(null)}
                                  disabled={busy || saving}
                                  className="cursor-pointer rounded-[8px] border border-line-2 bg-white px-3 py-1 text-[12.5px] font-medium text-ink"
                                >
                                  Cancel
                                </button>
                              </div>
                            </div>
                          )}
                        </td>
                        <td className="px-3 py-2.5">
                          <input
                            type="date"
                            value={rowForm.ts}
                            onChange={(e) => setSpotlogField(s.spotId, { ts: e.target.value })}
                            disabled={saving}
                            className={`${DM_INPUT} min-w-[135px]`}
                          />
                        </td>
                        <td className="px-3 py-2.5">
                          <select
                            value={rowForm.isAlive ? 'alive' : 'dead'}
                            onChange={(e) => setSpotlogField(s.spotId, { isAlive: e.target.value === 'alive' })}
                            disabled={saving}
                            className={DM_INPUT}
                          >
                            <option value="alive">Alive</option>
                            <option value="dead">Dead</option>
                          </select>
                        </td>
                        <td className="px-3 py-2.5">
                          <input
                            value={rowForm.latitude}
                            onChange={(e) => setSpotlogField(s.spotId, { latitude: e.target.value })}
                            disabled={saving}
                            className={`${DM_INPUT} min-w-[100px] font-mono`}
                          />
                        </td>
                        <td className="px-3 py-2.5">
                          <input
                            value={rowForm.longitude}
                            onChange={(e) => setSpotlogField(s.spotId, { longitude: e.target.value })}
                            disabled={saving}
                            className={`${DM_INPUT} min-w-[100px] font-mono`}
                          />
                        </td>
                        <td className="px-3 py-2.5">
                          <input
                            value={rowForm.placeName}
                            onChange={(e) => setSpotlogField(s.spotId, { placeName: e.target.value })}
                            disabled={saving}
                            className={`${DM_INPUT} min-w-[140px]`}
                          />
                        </td>
                        <td className="px-3 py-2.5">
                          <input
                            value={rowForm.gridRef}
                            onChange={(e) => setSpotlogField(s.spotId, { gridRef: e.target.value })}
                            disabled={saving}
                            className={`${DM_INPUT} min-w-[100px] font-mono`}
                          />
                        </td>
                        <td className="px-3 py-2.5">
                          <input
                            value={rowForm.email}
                            onChange={(e) => setSpotlogField(s.spotId, { email: e.target.value })}
                            disabled={saving}
                            className={`${DM_INPUT} min-w-[160px]`}
                          />
                        </td>
                        <td className="px-3 py-2.5">
                          <input
                            value={rowForm.age}
                            onChange={(e) => setSpotlogField(s.spotId, { age: e.target.value })}
                            disabled={saving}
                            className={`${DM_INPUT} min-w-[90px]`}
                          />
                        </td>
                        <td className="px-3 py-2.5">
                          <textarea
                            value={rowForm.notes}
                            onChange={(e) => setSpotlogField(s.spotId, { notes: e.target.value })}
                            disabled={saving}
                            rows={1}
                            className={`${DM_INPUT} min-w-[160px] resize-y`}
                          />
                        </td>
                        <td className="px-3 py-2.5 text-center text-slate">{s.photoCount || '—'}</td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}
    </div>
  );
}

/* -------------------------- Configuration -------------------------- */

function Configuration({
  colours,
  onToggle,
}: {
  colours: RingColourOption[];
  onToggle: (name: string) => void;
}) {
  const enabledCount = colours.filter((c) => c.enabled).length;

  return (
    <div className="max-w-[720px]">
      <h1 className="m-0 mb-1 font-serif text-[28px] font-semibold text-ink">Configuration</h1>
      <p className="m-0 mb-5 text-[14.5px] text-slate">
        Enable or disable the ring colours offered in the public sighting form. Disabled colours are
        hidden from the colour selector.
      </p>

      <div className="rounded-2xl border border-line bg-cream p-6 shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
        <div className="mb-4 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">
          Ring colours{' '}
          <span className="text-[#a89a7c]">
            ({enabledCount} of {colours.length} enabled)
          </span>
        </div>

        <div className="flex flex-wrap gap-2.5">
          {colours.map((c) => (
            <button
              key={c.name}
              onClick={() => onToggle(c.name)}
              aria-pressed={c.enabled}
              className={`flex cursor-pointer items-center gap-2 rounded-[20px] border px-3.5 py-2 text-[13.5px] font-medium transition-colors ${
                c.enabled
                  ? 'border-teal bg-white text-ink'
                  : 'border-dashed border-line-2 bg-[#efe8d7] text-[#9aa0a2]'
              }`}
            >
              <span
                className="h-3.5 w-3.5 flex-none rounded-full border border-black/15"
                style={{ background: ringColourHex(c.name), opacity: c.enabled ? 1 : 0.4 }}
              />
              <span className={c.enabled ? '' : 'line-through'}>{c.name}</span>
              <span
                className={`ml-1 text-[11px] font-semibold uppercase tracking-[0.04em] ${
                  c.enabled ? 'text-teal-deep' : 'text-[#b0b4b6]'
                }`}
              >
                {c.enabled ? 'On' : 'Off'}
              </span>
            </button>
          ))}
        </div>

        <p className="mt-4 text-[12.5px] text-sand">Click a colour to toggle it on or off.</p>
      </div>

      <div className="mt-5">
        <NotificationRecipients />
      </div>
    </div>
  );
}

/* ------------------------------ Export ----------------------------- */

const FORMAT_SELECT =
  'w-full rounded-[10px] border border-line-2 bg-white px-[13px] py-2.5 text-[14px] text-ink outline-none focus:border-teal';
const EXPORT_LABEL = 'mb-1.5 block text-[11.5px] font-bold uppercase tracking-[0.05em] text-slate-2';
const EXPORT_BTN =
  'flex cursor-pointer items-center gap-2 rounded-[10px] border border-rust bg-rust px-[22px] py-3 text-[14.5px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.26)] disabled:cursor-not-allowed disabled:opacity-50';

function Export() {
  const [since, setSince] = useState('');
  const [format, setFormat] = useState<'csv' | 'xlsx'>('xlsx');
  const [downloading, setDownloading] = useState(false);
  const [error, setError] = useState('');

  const [visitorSince, setVisitorSince] = useState('');
  const [visitorFormat, setVisitorFormat] = useState<'csv' | 'xlsx'>('xlsx');
  const [visitorDownloading, setVisitorDownloading] = useState(false);
  const [visitorError, setVisitorError] = useState('');

  async function download() {
    if (!since) {
      setError('Pick a date first.');
      return;
    }
    setError('');
    setDownloading(true);
    try {
      await api.exportBirds(since, format);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'The export failed.');
    } finally {
      setDownloading(false);
    }
  }

  async function downloadVisitors() {
    setVisitorError('');
    setVisitorDownloading(true);
    try {
      await api.exportVisitors(visitorFormat, visitorSince || undefined);
    } catch (e) {
      setVisitorError(e instanceof Error ? e.message : 'The export failed.');
    } finally {
      setVisitorDownloading(false);
    }
  }

  return (
    <div className="max-w-[640px]">
      <h1 className="m-0 mb-1 font-serif text-[28px] font-semibold text-ink">Export data</h1>
      <p className="m-0 mb-5 text-[14.5px] text-slate">Download scheme data as a spreadsheet.</p>

      <div className="mb-5 rounded-2xl border border-line bg-cream p-6 shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
        <div className="mb-1 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">Gull records</div>
        <p className="m-0 mb-4 text-[13px] text-sand">
          The original ringing capture plus all re-sightings for each gull seen since a date.
        </p>
        <div className="mb-5 grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div>
            <label className={EXPORT_LABEL}>
              Seen since <span className="text-rust">*</span>
            </label>
            <input
              type="date"
              value={since}
              max={todayIso()}
              onChange={(e) => setSince(e.target.value)}
              className={FORMAT_SELECT}
            />
          </div>
          <div>
            <label className={EXPORT_LABEL}>Format</label>
            <select value={format} onChange={(e) => setFormat(e.target.value as 'csv' | 'xlsx')} className={FORMAT_SELECT}>
              <option value="xlsx">Excel (.xlsx)</option>
              <option value="csv">CSV (.csv)</option>
            </select>
          </div>
        </div>

        <button onClick={download} disabled={downloading || !since} className={EXPORT_BTN}>
          <FileDownIcon />
          {downloading ? 'Preparing…' : `Download ${format === 'xlsx' ? 'Excel' : 'CSV'}`}
        </button>

        {error && (
          <div className="mt-3 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]">
            {error}
          </div>
        )}
      </div>

      <div className="rounded-2xl border border-line bg-cream p-6 shadow-[0_4px_16px_rgba(20,38,47,0.05)]">
        <div className="mb-1 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">Visitors</div>
        <p className="m-0 mb-4 text-[13px] text-sand">
          Every page visitor (IP records) with their IP-derived location and submission flags.
          Visitors aren't pruned, so once there are too many for one export, only a narrower date
          range can be downloaded.
        </p>
        <div className="mb-5 grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div>
            <label className={EXPORT_LABEL}>Seen since (optional)</label>
            <input
              type="date"
              value={visitorSince}
              max={todayIso()}
              onChange={(e) => setVisitorSince(e.target.value)}
              className={FORMAT_SELECT}
            />
          </div>
          <div>
            <label className={EXPORT_LABEL}>Format</label>
            <select
              value={visitorFormat}
              onChange={(e) => setVisitorFormat(e.target.value as 'csv' | 'xlsx')}
              className={FORMAT_SELECT}
            >
              <option value="xlsx">Excel (.xlsx)</option>
              <option value="csv">CSV (.csv)</option>
            </select>
          </div>
        </div>

        <button onClick={downloadVisitors} disabled={visitorDownloading} className={EXPORT_BTN}>
          <FileDownIcon />
          {visitorDownloading ? 'Preparing…' : `Download ${visitorFormat === 'xlsx' ? 'Excel' : 'CSV'}`}
        </button>

        {/* A date input reports an empty value until fully typed — this makes that state visible
            rather than silently exporting everything when only part of a date was entered. */}
        <p className="m-0 mt-2.5 text-[12px] text-sand">
          {visitorSince ? `Exporting visitors seen since ${visitorSince}.` : 'Exporting all visitors.'}
        </p>

        {visitorError && (
          <div className="mt-3 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]">
            {visitorError}
          </div>
        )}
      </div>
    </div>
  );
}
