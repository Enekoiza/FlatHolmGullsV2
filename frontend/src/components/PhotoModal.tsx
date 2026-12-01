import { useEffect } from 'react';
import type { PhotoDto } from '../services/api';
import { photoUrl } from '../services/api';
import { AdminPhotoImage } from './AdminPhotoImage';
import { CloseIcon } from './icons';

export function PhotoModal({
  photos,
  authenticated = false,
  onClose,
}: {
  photos: PhotoDto[];
  authenticated?: boolean;
  onClose: () => void;
}) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    document.addEventListener('keydown', onKey);

    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';

    return () => {
      document.removeEventListener('keydown', onKey);
      document.body.style.overflow = previousOverflow;
    };
  }, [onClose]);

  return (
    <div
      onClick={onClose}
      className="fixed inset-0 z-[1400] flex items-center justify-center bg-[rgba(11,35,44,0.72)] p-6"
    >
      <div
        onClick={(e) => e.stopPropagation()}
        className="relative max-h-[85vh] w-full max-w-[900px] overflow-y-auto rounded-2xl border border-line bg-cream p-5 shadow-[0_20px_60px_rgba(6,20,26,0.4)]"
      >
        <button
          onClick={onClose}
          aria-label="Close"
          className="absolute right-4 top-4 z-10 cursor-pointer rounded-full border border-line-2 bg-white p-1.5 text-ink-2 shadow-[0_2px_8px_rgba(20,38,47,0.15)]"
        >
          <CloseIcon />
        </button>

        <div className="mb-3 text-[13px] font-bold uppercase tracking-[0.06em] text-slate-2">
          {photos.length > 1 ? `${photos.length} photos` : 'Photo'}
        </div>

        <div className={photos.length > 1 ? 'grid grid-cols-1 gap-4 sm:grid-cols-2' : ''}>
          {photos.map((photo) =>
            authenticated ? (
              <AdminPhotoImage
                key={photo.id}
                path={photo.url}
                alt="Sighting"
                className="w-full rounded-xl border border-line object-contain"
              />
            ) : (
              <img
                key={photo.id}
                src={photoUrl(photo)}
                alt="Sighting"
                className="w-full rounded-xl border border-line object-contain"
              />
            ),
          )}
        </div>
      </div>
    </div>
  );
}
