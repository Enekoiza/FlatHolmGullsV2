import { useEffect, useState } from 'react';
import type { ReactNode } from 'react';
import * as api from '../services/api';
import type { GalleryPhoto } from '../services/api';
import { photoUrl } from '../services/api';
import { PhotoModal } from './PhotoModal';

export function AdminGallery() {
  const [photos, setPhotos] = useState<GalleryPhoto[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [active, setActive] = useState<GalleryPhoto | null>(null);

  useEffect(() => {
    let isActive = true;
    setLoading(true);
    api
      .getAdminGalleryPhotos()
      .then((r) => {
        if (isActive) {
          setPhotos(r.photos);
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
  }, []);

  const items = photos ?? [];

  return (
    <div>
      <div className="mb-4">
        <h1 className="m-0 font-serif text-[28px] font-semibold text-ink">Gallery</h1>
        <p className="m-0 mt-0.5 text-[14px] text-slate">
          {loading ? 'Loading…' : `${items.length} photo${items.length === 1 ? '' : 's'}`}
        </p>
      </div>

      {loading ? (
        <PanelMessage>Loading…</PanelMessage>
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
                  src={photoUrl(photo)}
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
