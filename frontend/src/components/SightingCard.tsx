import { useId } from 'react';
import type { AdminSpotlog } from '../services/api';

/**
 * A read-only summary of one sighting; the whole card is the control that opens it for editing.
 * While disabled, the card is inert.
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
  const summaryId = useId();
  const { photoCount } = sighting;

  return (
    <button
      type="button"
      onClick={onOpen}
      disabled={disabled}
      aria-label={`Edit sighting of ${sighting.sightedDateDisplay}`}
      aria-describedby={summaryId}
      className="flex h-full w-full cursor-pointer flex-col rounded-[14px] border border-line bg-white p-4 text-left shadow-[0_4px_14px_rgba(20,38,47,0.05)] enabled:hover:border-teal focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-teal disabled:cursor-not-allowed disabled:opacity-60"
    >
      <span id={summaryId} className="flex w-full flex-1 flex-col gap-2">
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
        <span className="mt-auto flex items-center justify-between gap-3 border-t border-line-3 pt-2 text-[12.5px] text-slate">
          <span className="min-w-0 truncate">{sighting.email ?? 'No email'}</span>
          <span className="flex-none">
            {photoCount === 0 ? 'No photos' : `${photoCount} photo${photoCount === 1 ? '' : 's'}`}
          </span>
        </span>
      </span>
    </button>
  );
}
