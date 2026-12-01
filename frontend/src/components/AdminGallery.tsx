import { useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import * as api from '../services/api';
import type { GalleryFilter, GalleryPhoto } from '../services/api';
import { AdminPhotoImage } from './AdminPhotoImage';
import { PhotoModal } from './PhotoModal';
import { PageHeader } from './PageHeader';
import { Skeleton, SkeletonLine } from './Skeleton';

const GALLERY_PAGE_SIZE = 100;

const FILTERS: { value: GalleryFilter; label: string }[] = [
  { value: 'all', label: 'All' },
  { value: 'pending', label: 'Unreviewed' },
  { value: 'hidden', label: 'Hidden only' },
  { value: 'reported', label: 'Reported since review' },
];

const ACTION_BUTTON =
  'cursor-pointer rounded-lg border border-line-2 bg-white px-2.5 py-1.5 text-[12px] font-semibold text-ink disabled:cursor-not-allowed disabled:opacity-50';

type GalleryState = { photos: GalleryPhoto[] | null; totalCount: number };

// Every action marks the photo as reviewed, so it leaves "Unreviewed" and "Reported since
// review"; the reload that follows brings it back if a newer report arrived meanwhile. Dates are
// not compared on the client because the server sends them without a time zone.
function staysAfterModeration(filter: GalleryFilter, isHidden: boolean): boolean {
  switch (filter) {
    case 'pending':
    case 'reported':
      return false;
    case 'hidden':
      return isHidden;
    default:
      return true;
  }
}

// If the list on screen no longer holds the photo, the page or filter changed while the action
// was pending, so neither list nor count is touched and the reload resolves it. If the page
// empties but the server still has more, keep its last total and show the skeleton until the
// reload fills the page or steps back.
function withoutPhoto(state: GalleryState, id: number): GalleryState {
  if (!state.photos || !state.photos.some((p) => p.id === id)) return state;
  const remaining = state.photos.filter((p) => p.id !== id);
  const count = Math.max(0, state.totalCount - 1);
  if (remaining.length === 0 && count > 0) return { photos: null, totalCount: state.totalCount };
  return { photos: remaining, totalCount: count };
}

function withId(ids: ReadonlySet<number>, id: number): ReadonlySet<number> {
  return new Set(ids).add(id);
}

function withoutId(ids: ReadonlySet<number>, id: number): ReadonlySet<number> {
  if (!ids.has(id)) return ids;
  const next = new Set(ids);
  next.delete(id);
  return next;
}

export function AdminGallery() {
  const [page, setPage] = useState(1);
  const [gallery, setGallery] = useState<GalleryState>({ photos: null, totalCount: 0 });
  const [error, setError] = useState('');
  const [active, setActive] = useState<GalleryPhoto | null>(null);
  const [filter, setFilter] = useState<GalleryFilter>('all');
  const filterRef = useRef(filter);
  const [reloadKey, setReloadKey] = useState(0);
  const [busyIds, setBusyIds] = useState<ReadonlySet<number>>(() => new Set());
  const [actionError, setActionError] = useState('');

  useEffect(() => {
    let isActive = true;
    api
      .getAdminGalleryPhotos(page, GALLERY_PAGE_SIZE, filter)
      .then((r) => {
        if (!isActive) return;
        const lastPage = Math.max(1, Math.ceil(r.totalCount / GALLERY_PAGE_SIZE));
        if (r.photos.length === 0 && page > lastPage) {
          setGallery((g) => ({ ...g, photos: null }));
          setError('');
          setPage(lastPage);
          return;
        }
        setGallery({ photos: r.photos, totalCount: r.totalCount });
        setError('');
      })
      .catch((e) => {
        if (!isActive) return;
        setError(e instanceof Error ? e.message : 'Could not load the gallery.');
      });
    return () => {
      isActive = false;
    };
  }, [page, filter, reloadKey]);

  const { photos, totalCount } = gallery;
  const loading = photos === null && !error;
  const items = photos ?? [];
  const notice = actionError || (photos ? error : '');
  const totalPages = Math.max(1, Math.ceil(totalCount / GALLERY_PAGE_SIZE));

  // Only called by the buttons, which are disabled at either end, so the page always changes
  // and the fetch it triggers is what removes the skeleton, including the step back after a fetch
  // that comes back empty and out of range.
  const goToPage = (next: number) => {
    setGallery((g) => ({ ...g, photos: null }));
    setError('');
    setPage(next);
  };

  const changeFilter = (next: GalleryFilter) => {
    if (next === filter) return;
    setGallery((g) => ({ ...g, photos: null }));
    setError('');
    setActionError('');
    setPage(1);
    filterRef.current = next;
    setFilter(next);
  };

  const moderate = async (photo: GalleryPhoto, action: api.PhotoModerationAction) => {
    setBusyIds((ids) => withId(ids, photo.id));
    setActionError('');
    setError('');
    try {
      await api.moderateAdminPhoto(photo.id, action);
      const reviewedAt = new Date().toISOString();
      const isHidden = action === 'hide' ? true : action === 'show' ? false : photo.isHidden;
      // filterRef is used because, if the filter changed during the action, the list on screen
      // belongs to the new filter (changeFilter clears the old one). Every action reloads so an
      // earlier refresh already in flight cannot overwrite this change, since the effect cleanup
      // discards it.
      if (staysAfterModeration(filterRef.current, isHidden)) {
        setGallery((g) =>
          g.photos
            ? { ...g, photos: g.photos.map((p) => (p.id === photo.id ? { ...p, isHidden, reviewedAt } : p)) }
            : g,
        );
      } else {
        setGallery((g) => withoutPhoto(g, photo.id));
      }
      setReloadKey((k) => k + 1);
    } catch (e) {
      setActionError(e instanceof Error ? e.message : 'Could not update the photo.');
    } finally {
      setBusyIds((ids) => withoutId(ids, photo.id));
    }
  };

  const remove = async (photo: GalleryPhoto) => {
    if (!window.confirm("Delete this photo? The file is removed too and this can't be undone.")) return;
    setBusyIds((ids) => withId(ids, photo.id));
    setActionError('');
    setError('');
    try {
      await api.deleteAdminPhoto(photo.id);
      setGallery((g) => withoutPhoto(g, photo.id));
      setReloadKey((k) => k + 1);
    } catch (e) {
      setActionError(e instanceof Error ? e.message : 'Could not delete the photo.');
    } finally {
      setBusyIds((ids) => withoutId(ids, photo.id));
    }
  };

  return (
    <div>
      <PageHeader
        size="admin"
        title="Gallery"
        description={
          loading ? (
            <SkeletonLine className="h-3.5 w-40" />
          ) : (
            `${totalCount} photo${totalCount === 1 ? '' : 's'} — page ${page} of ${totalPages}`
          )
        }
        actions={
          <>
            <button
              onClick={() => goToPage(page - 1)}
              disabled={page <= 1 || loading}
              className="cursor-pointer rounded-[10px] border border-line-2 bg-white px-3 py-2.5 text-[13px] font-semibold text-ink disabled:cursor-not-allowed disabled:opacity-50"
            >
              Prev
            </button>
            <button
              onClick={() => goToPage(page + 1)}
              disabled={page >= totalPages || loading}
              className="cursor-pointer rounded-[10px] border border-line-2 bg-white px-3 py-2.5 text-[13px] font-semibold text-ink disabled:cursor-not-allowed disabled:opacity-50"
            >
              Next
            </button>
          </>
        }
      />

      <div className="mb-4 flex flex-wrap gap-2" role="group" aria-label="Filter photos">
        {FILTERS.map(({ value, label }) => (
          <button
            key={value}
            type="button"
            aria-pressed={filter === value}
            onClick={() => changeFilter(value)}
            className={`cursor-pointer rounded-full border px-3.5 py-1.5 text-[12.5px] font-semibold ${
              filter === value ? 'border-ink bg-ink text-cream' : 'border-line-2 bg-white text-ink'
            }`}
          >
            {label}
          </button>
        ))}
      </div>

      {notice && (
        <div role="alert" className="mb-4">
          <PanelMessage error>{notice}</PanelMessage>
        </div>
      )}

      {loading ? (
        <Skeleton variant="gallery" />
      ) : photos === null ? (
        <PanelMessage error>{error}</PanelMessage>
      ) : items.length === 0 ? (
        <PanelMessage>No photos yet.</PanelMessage>
      ) : (
        <ul className="grid grid-cols-2 gap-4 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5">
          {items.map((photo) => (
            <li
              key={photo.id}
              className="flex flex-col overflow-hidden rounded-[14px] border border-line bg-cream shadow-[0_4px_16px_rgba(20,38,47,0.05)]"
            >
              <button
                type="button"
                onClick={() => setActive(photo)}
                aria-label={`View photo of ${photo.displayRing ?? 'unattributed sighting'}`}
                className="group aspect-square w-full cursor-pointer overflow-hidden bg-cream-3"
              >
                <AdminPhotoImage
                  path={photo.thumbnailUrl}
                  alt={photo.displayRing ?? 'Unattributed sighting photo'}
                  className={`h-full w-full object-cover transition-transform group-hover:scale-105 ${
                    photo.isHidden ? 'opacity-40 grayscale' : ''
                  }`}
                />
              </button>
              <div className="flex flex-col gap-0.5 px-3 pt-2.5">
                <span className="truncate text-[13.5px] font-semibold text-ink">
                  {photo.displayRing ?? 'Unattributed'}
                </span>
                <span className="text-[11.5px] text-slate">
                  Seen: {photo.sightedDateDisplay ?? '—'}
                </span>
                <span className="text-[11.5px] text-slate">
                  Registered: {photo.submissionDateDisplay ?? '—'}
                </span>
                <PhotoBadges photo={photo} />
              </div>
              <div className="mt-auto flex flex-wrap gap-1.5 px-3 pb-3 pt-2.5">
                {!photo.reviewedAt && (
                  <button
                    type="button"
                    disabled={busyIds.has(photo.id)}
                    onClick={() => void moderate(photo, 'review')}
                    className={ACTION_BUTTON}
                  >
                    Approve
                  </button>
                )}
                <button
                  type="button"
                  disabled={busyIds.has(photo.id)}
                  onClick={() => void moderate(photo, photo.isHidden ? 'show' : 'hide')}
                  className={ACTION_BUTTON}
                >
                  {photo.isHidden ? 'Show' : 'Hide'}
                </button>
                <button
                  type="button"
                  disabled={busyIds.has(photo.id)}
                  onClick={() => void remove(photo)}
                  className={`${ACTION_BUTTON} text-[#9c3a24]`}
                >
                  Delete
                </button>
              </div>
            </li>
          ))}
        </ul>
      )}

      {active && <PhotoModal photos={[active]} authenticated onClose={() => setActive(null)} />}
    </div>
  );
}

function PhotoBadges({ photo }: { photo: GalleryPhoto }) {
  const badges: { text: string; tone: string }[] = [];
  if (photo.isHidden) badges.push({ text: 'Hidden', tone: 'bg-[#fbeae5] text-[#9c3a24]' });
  if (photo.reportCount > 0) {
    badges.push({ text: `Reported ×${photo.reportCount}`, tone: 'bg-[#fff1d6] text-[#8a5a00]' });
  }
  if (!photo.reviewedAt) badges.push({ text: 'Not reviewed', tone: 'bg-cream-3 text-slate' });
  if (badges.length === 0) return null;
  return (
    <div className="mt-1 flex flex-wrap gap-1">
      {badges.map((b) => (
        <span key={b.text} className={`rounded-full px-2 py-0.5 text-[10.5px] font-semibold ${b.tone}`}>
          {b.text}
        </span>
      ))}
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
