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

function matchesFilter(photo: GalleryPhoto, filter: GalleryFilter): boolean {
  switch (filter) {
    case 'pending':
      return !photo.reviewedAt;
    case 'hidden':
      return photo.isHidden;
    case 'reported':
      return (
        photo.reportCount > 0 &&
        (!photo.reviewedAt ||
          (photo.lastReportedAt !== null && Date.parse(photo.lastReportedAt) > Date.parse(photo.reviewedAt)))
      );
    default:
      return true;
  }
}

export function AdminGallery() {
  const [page, setPage] = useState(1);
  const [photos, setPhotos] = useState<GalleryPhoto[] | null>(null);
  const [totalCount, setTotalCount] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [active, setActive] = useState<GalleryPhoto | null>(null);
  const [filter, setFilter] = useState<GalleryFilter>('all');
  const filterRef = useRef(filter);
  const [reloadKey, setReloadKey] = useState(0);
  const [busyId, setBusyId] = useState<number | null>(null);
  const [actionError, setActionError] = useState('');

  useEffect(() => {
    let isActive = true;
    api
      .getAdminGalleryPhotos(page, GALLERY_PAGE_SIZE, filter)
      .then((r) => {
        if (!isActive) return;
        const lastPage = Math.max(1, Math.ceil(r.totalCount / GALLERY_PAGE_SIZE));
        if (r.photos.length === 0 && page > lastPage) {
          setLoading(true);
          setPage(lastPage);
          return;
        }
        setPhotos(r.photos);
        setTotalCount(r.totalCount);
        setError('');
        setLoading(false);
      })
      .catch((e) => {
        if (!isActive) return;
        setError(e instanceof Error ? e.message : 'Could not load the gallery.');
        setLoading(false);
      });
    return () => {
      isActive = false;
    };
  }, [page, filter, reloadKey]);

  const items = photos ?? [];
  const totalPages = Math.max(1, Math.ceil(totalCount / GALLERY_PAGE_SIZE));

  // Only called by the buttons, which are disabled at either end, so the page always changes
  // and the fetch it triggers is what ends the loading state. (A fetch that comes back empty and
  // out of range also changes the page, stepping back to the last one.)
  const goToPage = (next: number) => {
    setLoading(true);
    setPage(next);
  };

  const changeFilter = (next: GalleryFilter) => {
    if (next === filter) return;
    setLoading(true);
    setActionError('');
    setPage(1);
    filterRef.current = next;
    setFilter(next);
  };

  const moderate = async (photo: GalleryPhoto, action: api.PhotoModerationAction) => {
    setBusyId(photo.id);
    setActionError('');
    try {
      await api.moderateAdminPhoto(photo.id, action);
      const reviewedAt = new Date().toISOString();
      const isHidden = action === 'hide' ? true : action === 'show' ? false : photo.isHidden;
      if (filterRef.current !== filter) {
        // The list on screen belongs to another filter and may have been fetched before this
        // change landed, so reload it rather than edit it.
        setReloadKey((k) => k + 1);
      } else if (matchesFilter({ ...photo, isHidden, reviewedAt }, filter)) {
        setPhotos((current) =>
          (current ?? []).map((p) => (p.id === photo.id ? { ...p, isHidden, reviewedAt } : p)),
        );
      } else {
        setPhotos((current) => (current ?? []).filter((p) => p.id !== photo.id));
        setTotalCount((count) => Math.max(0, count - 1));
        // Refetch so the server's paging catches up with the photo that left.
        setReloadKey((k) => k + 1);
      }
    } catch (e) {
      setActionError(e instanceof Error ? e.message : 'Could not update the photo.');
    } finally {
      setBusyId(null);
    }
  };

  const remove = async (photo: GalleryPhoto) => {
    if (!window.confirm("Delete this photo? The file is removed too and this can't be undone.")) return;
    setBusyId(photo.id);
    setActionError('');
    try {
      await api.deleteAdminPhoto(photo.id);
      setPhotos((current) => (current ?? []).filter((p) => p.id !== photo.id));
      setTotalCount((count) => Math.max(0, count - 1));
      setReloadKey((k) => k + 1);
    } catch (e) {
      setActionError(e instanceof Error ? e.message : 'Could not delete the photo.');
    } finally {
      setBusyId(null);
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

      {actionError && (
        <div role="alert" className="mb-4">
          <PanelMessage error>{actionError}</PanelMessage>
        </div>
      )}

      {loading ? (
        <Skeleton variant="gallery" />
      ) : error ? (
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
                    disabled={busyId === photo.id}
                    onClick={() => void moderate(photo, 'review')}
                    className={ACTION_BUTTON}
                  >
                    Approve
                  </button>
                )}
                <button
                  type="button"
                  disabled={busyId === photo.id}
                  onClick={() => void moderate(photo, photo.isHidden ? 'show' : 'hide')}
                  className={ACTION_BUTTON}
                >
                  {photo.isHidden ? 'Show' : 'Hide'}
                </button>
                <button
                  type="button"
                  disabled={busyId === photo.id}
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
