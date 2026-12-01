import { useEffect, useState } from 'react';
import type { ReactNode } from 'react';
import * as api from '../services/api';
import type { GalleryPhoto } from '../services/api';
import { photoThumbnailUrl } from '../services/api';
import { PhotoModal } from './PhotoModal';
import { PageHeader } from './PageHeader';
import { Skeleton } from './Skeleton';

const GALLERY_PAGE_SIZE = 100;

export function AdminGallery() {
  const [page, setPage] = useState(1);
  const [photos, setPhotos] = useState<GalleryPhoto[] | null>(null);
  const [totalCount, setTotalCount] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [active, setActive] = useState<GalleryPhoto | null>(null);

  useEffect(() => {
    let isActive = true;
    api
      .getAdminGalleryPhotos(page, GALLERY_PAGE_SIZE)
      .then((r) => {
        if (isActive) {
          setPhotos(r.photos);
          setTotalCount(r.totalCount);
          setError('');
        }
      })
      .catch((e) => {
        if (isActive) setError(e instanceof Error ? e.message : 'Could not load the gallery.');
      })
      .finally(() => {
        if (isActive) setLoading(false);
      });
    return () => {
      isActive = false;
    };
  }, [page]);

  const items = photos ?? [];
  const totalPages = Math.max(1, Math.ceil(totalCount / GALLERY_PAGE_SIZE));

  // Only called by the buttons, which are disabled at either end, so the page always changes
  // and the fetch it triggers is what ends the loading state.
  const goToPage = (next: number) => {
    setLoading(true);
    setPage(next);
  };

  return (
    <div>
      <PageHeader
        size="admin"
        title="Gallery"
        description={
          loading ? (
            <span
              aria-hidden="true"
              className="inline-block h-3.5 w-40 animate-pulse rounded-md bg-line align-middle motion-reduce:animate-none"
            />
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

      {loading ? (
        <Skeleton variant="gallery" />
      ) : error ? (
        <PanelMessage error>{error}</PanelMessage>
      ) : items.length === 0 ? (
        <PanelMessage>No photos yet.</PanelMessage>
      ) : (
        <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5">
          {items.map((photo) => (
            <button
              key={photo.id}
              onClick={() => setActive(photo)}
              className="group flex cursor-pointer flex-col overflow-hidden rounded-[14px] border border-line bg-cream text-left shadow-[0_4px_16px_rgba(20,38,47,0.05)]"
            >
              <div className="aspect-square w-full overflow-hidden bg-cream-3">
                <img
                  src={photoThumbnailUrl(photo)}
                  alt={photo.displayRing ?? 'Unattributed sighting photo'}
                  loading="lazy"
                  decoding="async"
                  className="h-full w-full object-cover transition-transform group-hover:scale-105"
                />
              </div>
              <div className="flex flex-col gap-0.5 px-3 py-2.5">
                <span className="truncate text-[13.5px] font-semibold text-ink">
                  {photo.displayRing ?? 'Unattributed'}
                </span>
                <span className="text-[11.5px] text-slate">
                  Seen: {photo.sightedDateDisplay ?? '—'}
                </span>
                <span className="text-[11.5px] text-slate">
                  Registered: {photo.submissionDateDisplay ?? '—'}
                </span>
              </div>
            </button>
          ))}
        </div>
      )}

      {active && <PhotoModal photos={[active]} onClose={() => setActive(null)} />}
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
