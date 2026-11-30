import type { ReactNode } from 'react';
import { PinPreviewMap } from '../../maps';
import { formatDms } from '../../utils';
import { PhotoThumbnail } from './PhotoThumbnail';
import type { BirdDraft } from './record-form';
import { LABEL } from './styles';

const longDate = (isoDay: string) =>
  new Date(`${isoDay}T00:00:00`).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' });

function Detail({ label, value }: { label: string; value: string }) {
  return (
    <div className="min-w-0">
      <dt className={LABEL}>{label}</dt>
      <dd className="break-words text-[14px] text-ink">{value}</dd>
    </div>
  );
}

/** What every gull of a group shares: when, where and who. */
export function SharedDetails({
  date,
  lat,
  lon,
  observer,
  email,
  notifyOnFutureSightings,
}: {
  date: string;
  lat: number;
  lon: number;
  observer: string;
  email: string;
  notifyOnFutureSightings: boolean;
}) {
  const address = email.trim();

  return (
    <>
      <dl className="grid grid-cols-2 gap-3">
        <Detail label="Date seen" value={longDate(date)} />
        <Detail label="Coordinates" value={`${lat}, ${lon}`} />
        <Detail label="Observer name" value={observer.trim() || 'Anonymous'} />
        <Detail label="Email" value={address || 'Not given'} />
        <Detail
          label="Email me about new sightings"
          value={address !== '' && notifyOnFutureSightings ? 'Yes, for these gulls' : 'No'}
        />
      </dl>

      <div>
        {/* "isolate" keeps Leaflet's own stacking order inside this box. */}
        <div className="isolate h-[180px] flex-none overflow-hidden rounded-xl border border-line-2">
          <PinPreviewMap lat={lat} lon={lon} />
        </div>
        <div className="mt-1 font-mono text-[12px] text-sand">{formatDms(lat, lon)}</div>
      </div>
    </>
  );
}

/** One gull of a group as a list item, with anything extra to show under it. */
export function GullSummary({ bird, number, children }: { bird: BirdDraft; number: number; children?: ReactNode }) {
  const dead = bird.status === 'Dead';

  return (
    <li aria-label={`Gull ${number}`} className="rounded-xl border border-line-2 bg-white/70 p-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span className="font-mono text-[14px] font-bold text-ink">
          {bird.colour} {bird.ring.trim()}
        </span>
        <span
          className={`rounded-full px-2.5 py-0.5 text-[12px] font-semibold text-white ${
            dead ? 'bg-[#b8371f]' : 'bg-[#1c6b4a]'
          }`}
        >
          {bird.status}
        </span>
      </div>
      <div className="mt-1 text-[13px] text-slate">{bird.species}</div>
      {bird.notes.trim() !== '' && (
        <p className="mt-1.5 whitespace-pre-wrap break-words text-[13px] text-ink">{bird.notes.trim()}</p>
      )}
      {bird.photos.length === 0 ? (
        <div className="mt-1.5 text-[12.5px] text-sand">No photos</div>
      ) : (
        <div className="mt-2 flex flex-wrap gap-2">
          {bird.photos.map((photo, index) => (
            <div key={photo.id} className="h-14 w-14 overflow-hidden rounded-lg border border-line-2">
              <PhotoThumbnail file={photo.file} alt={`Gull ${number} photo ${index + 1}`} />
            </div>
          ))}
        </div>
      )}
      {children}
    </li>
  );
}
