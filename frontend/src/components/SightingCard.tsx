import { useId, useState } from 'react';
import type { AdminSpotlog } from '../services/api';
import { PhotoModal } from './PhotoModal';

// Text lies under the pointer-transparent layer, so a click on it reaches the edit button.
const TEXT = 'pointer-events-none peer-disabled:opacity-60';

/**
 * A summary of one sighting. A button covering the whole card opens it for editing, and a second
 * one above it shows the sighting's photos. While disabled, only the photos can be opened.
 */
export function SightingCard({
  sighting,
  onOpen,
  disabled = false,
}: {
  sighting: AdminSpotlog;
  onOpen?: () => void;
  disabled?: boolean;
}) {
  const id = useId();
  const [viewingPhotos, setViewingPhotos] = useState(false);
  const { photoCount } = sighting;
  // An API that predates the photo list leaves it out; only the count is shown then.
  const photos = sighting.photos ?? [];
  const photoTotal = photoCount === 0 ? 'No photos' : `${photoCount} photo${photoCount === 1 ? '' : 's'}`;
  const describedBy = [`${id}-summary`, `${id}-email`, photos.length === 0 && `${id}-photos`]
    .filter(Boolean)
    .join(' ');

  return (
    <div className="relative flex h-full w-full flex-col gap-2 rounded-[14px] border border-line bg-white p-4 text-left shadow-[0_4px_14px_rgba(20,38,47,0.05)]">
      <button
        type="button"
        onClick={onOpen}
        disabled={disabled}
        aria-label={`Edit sighting of ${sighting.sightedDateDisplay}`}
        aria-describedby={describedBy}
        className="peer absolute -inset-px cursor-pointer rounded-[14px] border border-transparent bg-transparent enabled:hover:border-teal focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-teal disabled:cursor-not-allowed"
      />
      <span id={`${id}-summary`} className={`flex w-full flex-1 flex-col gap-2 ${TEXT}`}>
        <span className="flex items-center justify-between gap-3">
          <span className="font-mono text-[15px] font-medium text-ink">{sighting.sightedDateDisplay}</span>
          <span
            className={`rounded-[20px] px-2.5 py-[3px] text-[11px] font-bold uppercase tracking-[0.05em] ${
              sighting.isAlive ? 'bg-[#e2f0e8] text-[#1c6b4a]' : 'bg-[#f7ded7] text-[#b8371f]'
            }`}
          >
            {sighting.isAlive ? 'Alive' : 'Dead'}
          </span>
        </span>
        <span className="break-words text-[14px] font-medium text-ink-2">
          {sighting.placeName ?? `${sighting.latitude.toFixed(5)}, ${sighting.longitude.toFixed(5)}`}
        </span>
        {sighting.notes && (
          <span className="line-clamp-3 break-words text-[13.5px] text-slate">{sighting.notes}</span>
        )}
      </span>
      <div className="flex w-full items-center justify-between gap-3 border-t border-line-3 pt-2 text-[12.5px] text-slate peer-disabled:[&>span]:opacity-60">
        <span id={`${id}-email`} className="pointer-events-none min-w-0 truncate">
          {sighting.email ?? 'No email'}
        </span>
        {photos.length > 0 ? (
          <button
            type="button"
            onClick={() => setViewingPhotos(true)}
            className="relative flex-none cursor-pointer rounded-[8px] border border-line-2 bg-white px-2.5 py-1 font-semibold text-ink hover:border-teal focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-teal"
          >
            View {photoTotal}
          </button>
        ) : (
          <span id={`${id}-photos`} className="pointer-events-none flex-none">
            {photoTotal}
          </span>
        )}
      </div>
      {viewingPhotos && <PhotoModal photos={photos} onClose={() => setViewingPhotos(false)} />}
    </div>
  );
}
