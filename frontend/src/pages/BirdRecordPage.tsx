import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import type { BirdRecordDto, PhotoDto } from '../services/api';
import * as api from '../services/api';
import type { MapPoint } from '../maps';
import { distFromHome, displayRing } from '../utils';
import { useSmallScreen } from '../use-small-screen';
import type { RepeatSighting } from '../types';
import { TrackerMap } from '../maps';
import { PhotoModal } from '../components/PhotoModal';
import { Switch } from '../components/Switch';
import { NewBadge } from '../components/NewBadge';
import { loadJourneyPreference, saveJourneyPreference } from '../services/journey-preference';
import { DownloadButtons } from '../components/DownloadButtons';
import { CheckIcon, ImageIcon } from '../components/icons';

/** The journey animation is announced as new until this moment, in the visitor's own time. */
const JOURNEY_NEW_UNTIL = new Date(2027, 1, 1);

interface Entry {
  id: string;
  kind: 'original' | 'resighting';
  dateIso: string;
  dateDisplay: string;
  lat: number | null;
  lon: number | null;
  place: string | null;
  isNew: boolean;
  /** Only resightings can have photos — they are linked to a spotlog's SpotId. */
  spotId: number | null;
}

export function BirdRecordPage({
  record,
  newSpotId,
  selectedSpotId = null,
  repeatSighting = null,
}: {
  record: BirdRecordDto;
  newSpotId: number | null;
  selectedSpotId?: number | null;
  repeatSighting?: RepeatSighting | null;
}) {
  const navigate = useNavigate();
  const bird = record.bird;
  const ring = displayRing(bird);

  const entries = useMemo<Entry[]>(() => {
    const resightings: Entry[] = record.sightings
      .map((s) => ({
        id: `spot-${s.spotId}`,
        kind: 'resighting' as const,
        dateIso: s.sightedDateUtc,
        dateDisplay: s.sightedDateDisplay,
        lat: s.latitude,
        lon: s.longitude,
        place: s.placeName,
        isNew: newSpotId != null && s.spotId === newSpotId,
        spotId: s.spotId,
      }))
      .sort((a, b) => b.dateIso.localeCompare(a.dateIso));

    const original: Entry = {
      id: 'original',
      kind: 'original',
      dateIso: bird.ringedDateUtc ?? '',
      dateDisplay: bird.ringedDateDisplay ?? '—',
      lat: bird.latitude,
      lon: bird.longitude,
      place: bird.placeName,
      isNew: false,
      spotId: null,
    };

    return [...resightings, original];
  }, [record.sightings, bird, newSpotId]);

  // Oldest first, so the ringing stays ahead of a sighting with the same date and time.
  const points = useMemo<MapPoint[]>(
    () =>
      entries
        .filter((e): e is Entry & { lat: number; lon: number } => e.lat != null && e.lon != null)
        .map((e) => ({ id: e.id, date: e.dateIso, lat: e.lat, lon: e.lon }))
        .reverse(),
    [entries],
  );

  const furthest = useMemo(() => {
    const distances = points.map((p) => distFromHome(p.lat, p.lon));
    return Math.round(Math.max(0, ...distances)).toLocaleString('en-GB');
  }, [points]);

  const initialSpotId = newSpotId ?? selectedSpotId;
  const [selectedId, setSelectedId] = useState<string | null>(
    initialSpotId != null ? `spot-${initialSpotId}` : null,
  );

  // Clicking a different row for the same ring in the admin table changes only
  // newSpotId/selectedSpotId, not the ring param the route effect keys on — without this, the
  // useState initialiser above only ran once and the map/history kept highlighting the
  // previous selection with no visible feedback.
  const [requestedSpotId, setRequestedSpotId] = useState(initialSpotId);
  if (requestedSpotId !== initialSpotId) {
    setRequestedSpotId(initialSpotId);
    if (initialSpotId != null) {
      setSelectedId(`spot-${initialSpotId}`);
    }
  }

  const photosBySpotId = useMemo(() => {
    const map = new Map<number, PhotoDto[]>();
    for (const photo of record.photos) {
      if (photo.spotId == null) continue;
      const existing = map.get(photo.spotId);
      if (existing) {
        existing.push(photo);
      } else {
        map.set(photo.spotId, [photo]);
      }
    }
    return map;
  }, [record.photos]);

  const [viewingPhotos, setViewingPhotos] = useState<PhotoDto[] | null>(null);

  const [animate, setAnimate] = useState(loadJourneyPreference);
  // The bird whose journey has already played, so it runs once per record.
  const [playedFor, setPlayedFor] = useState<string | null>(null);
  const [focusKey, setFocusKey] = useState(0);
  const [isNewFeature] = useState(() => Date.now() < JOURNEY_NEW_UNTIL.getTime());
  const [resetKey, setResetKey] = useState(0);
  const smallScreen = useSmallScreen();
  const hasRoute = points.length > 1;
  const canAnimate = !smallScreen && hasRoute;
  const journeyPending = hasRoute && animate && playedFor !== bird.publicId;
  const playing = !smallScreen && journeyPending;
  const finishJourney = useCallback(() => setPlayedFor(bird.publicId), [bird.publicId]);

  // Small screens show the static map, so shrinking to one ends the journey on the whole route.
  const [wasSmallScreen, setWasSmallScreen] = useState(smallScreen);
  if (wasSmallScreen !== smallScreen) {
    setWasSmallScreen(smallScreen);
    if (smallScreen && journeyPending) {
      setPlayedFor(bird.publicId);
      setResetKey((key) => key + 1);
    }
  }

  const mapRef = useRef<HTMLDivElement>(null);
  // Not right after a submission: the confirmation above the map has to stay on screen.
  const centreMap = (behavior: ScrollBehavior) => {
    if (newSpotId == null) mapRef.current?.scrollIntoView({ behavior, block: 'center' });
  };

  useEffect(() => {
    if (canAnimate && animate) centreMap('instant');
    // Once per record; the switch centres it again itself.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [bird.publicId]);

  const toggleAnimation = () => {
    saveJourneyPreference(!animate);
    setAnimate(!animate);
    setPlayedFor(null);
    if (animate) setResetKey((key) => key + 1);
    else centreMap('smooth');
  };

  const dot = '#2f7d8f';

  // Memoized so it keeps a stable identity across renders — passed as TrackerMap's onSelect,
  // which each SightingMarker's memoized eventHandlers depends on (see maps.tsx); an unstable
  // callback here would silently defeat that memoization.
  const selectEntry = useCallback((id: string) => {
    setSelectedId(id);
    if (playing) {
      finishJourney();
      setFocusKey((key) => key + 1);
    }
    if (smallScreen) {
      mapRef.current?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
  }, [playing, finishJourney, smallScreen]);

  return (
    <div>
      {newSpotId != null && (
        <div className="animate-fh-rise mb-4 flex items-center gap-2.5 rounded-xl border border-[#b9d7c5] bg-[#e6f0e9] px-4 py-3 text-[14px] text-[#1c6b4a]">
          <CheckIcon />
          <span>Sighting recorded — thank you. It’s highlighted below.</span>
          {repeatSighting && (
            <button
              type="button"
              onClick={() =>
                void navigate('/', {
                  state: {
                    repeatSighting: {
                      ring: repeatSighting.ring,
                      colour: repeatSighting.colour,
                      species: repeatSighting.species,
                    },
                  },
                })
              }
              className="ml-auto cursor-pointer rounded-[9px] border border-[#1c6b4a] bg-white px-3.5 py-1.5 text-[13px] font-semibold text-[#1c6b4a]"
            >
              Add another sighting of this bird
            </button>
          )}
        </div>
      )}

      <div className="mb-[18px] flex flex-wrap items-end justify-between gap-3.5 rounded-2xl border border-line bg-cream px-[22px] py-5 shadow-[0_5px_20px_rgba(20,38,47,0.06)]">
        <div className="min-w-[240px]">
          <div className="mb-1 text-[11.5px] font-semibold uppercase tracking-[0.14em] text-sand">
            Individual record
          </div>
          <div className="flex flex-wrap items-center gap-3">
            <h1 className="m-0 font-serif text-[32px] font-semibold text-ink">{ring}</h1>
            <span
              className={`rounded-[20px] px-2.5 py-[3px] text-[11px] font-bold uppercase tracking-[0.05em] ${
                bird.alive
                  ? 'bg-[#e2f0e8] text-[#1c6b4a]'
                  : 'bg-[#f7ded7] text-[#b8371f]'
              }`}
            >
              {bird.alive ? 'Alive' : 'Dead'}
            </span>
          </div>
          <div className="mt-[3px] text-[14.5px] text-slate">
            {bird.species ?? 'Unknown species'}
            {bird.placeName ? ` · Ringed at ${bird.placeName}` : ''}
          </div>
        </div>
        <div className="flex flex-wrap gap-[26px]">
          <Stat label="Age when ringed" value={bird.age ?? '—'} />
          <Stat label="Ringed" value={bird.ringedDateDisplay ?? '—'} />
          <Stat label="Re-sightings" value={String(record.sightings.length)} />
          <Stat label="Furthest from Flat Holm" value={`${furthest} km`} accent />
        </div>

        <div className="flex w-full flex-wrap items-center gap-2.5 border-t border-line-3 pt-4">
          <DownloadButtons
            onDownload={(format) => api.downloadBirdDocument(bird.publicId, bird.colourRingCode, format)}
          />
        </div>
      </div>

      <div className="flex flex-wrap items-stretch gap-[18px]">
        <div
          ref={mapRef}
          className="min-w-0 flex-[2_1_420px] scroll-mt-[80px] rounded-2xl border border-navy-edge bg-navy-2 p-3 shadow-[0_6px_22px_rgba(20,38,47,0.12)]"
        >
          <div className="h-[588px] w-full overflow-hidden rounded-[11px]">
            <TrackerMap
              ring={ring}
              sightings={points}
              selectedId={selectedId}
              onSelect={setSelectedId}
              journey={{ playing, onFinish: finishJourney }}
              focusKey={focusKey}
              resetKey={resetKey}
            />
          </div>
          {canAnimate && (
            <div className="mt-3 flex px-1 text-[13px] text-cream">
              <label className="flex items-center gap-2.5 font-semibold">
                <Switch checked={animate} onChange={toggleAnimation} aria-label="Animate journey" />
                Animate journey
                {isNewFeature && <NewBadge />}
              </label>
            </div>
          )}
        </div>

        <div className="flex min-w-0 flex-[1_1_320px] flex-col">
          <div className="mx-0.5 mb-3 mt-0.5 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">
            Sighting history <span className="text-[#a89a7c]">({entries.length})</span>
          </div>
          <div className="flex max-h-[620px] flex-col gap-2.5 overflow-y-auto pr-1">
            {entries.map((e) => {
              const selected = e.id === selectedId;
              const hasCoords = e.lat != null && e.lon != null;
              const photos = e.spotId != null ? photosBySpotId.get(e.spotId) : undefined;
              return (
                <div
                  key={e.id}
                  role="button"
                  tabIndex={0}
                  onClick={() => selectEntry(e.id)}
                  onKeyDown={(ev) => {
                    if (ev.key === 'Enter' || ev.key === ' ') {
                      ev.preventDefault();
                      selectEntry(e.id);
                    }
                  }}
                  className={`block w-full cursor-pointer rounded-xl border p-[13px_15px] text-left transition-all ${
                    selected
                      ? 'border-rust bg-[#fff6f2] shadow-[0_5px_16px_rgba(216,69,42,0.15)]'
                      : 'border-[#e0d3ba] bg-cream shadow-[0_1px_2px_rgba(20,38,47,0.04)]'
                  }`}
                >
                  <div className="mb-[5px] flex items-center gap-2">
                    <span className="h-[9px] w-[9px] flex-none rounded-full" style={{ background: dot }} />
                    <span className="font-mono text-[13.5px] font-medium text-ink">{e.dateDisplay}</span>
                    {e.isNew && <NewBadge />}
                    <span
                      className={`ml-auto rounded-[20px] px-2 py-0.5 text-[10.5px] font-semibold uppercase tracking-[0.04em] ${
                        e.kind === 'original'
                          ? 'bg-[#e7ddc4] text-[#7a6a44]'
                          : 'bg-[#dbe9ec] text-[#1a5566]'
                      }`}
                    >
                      {e.kind === 'original' ? 'Original Capture' : 'Resighting'}
                    </span>
                  </div>
                  {e.place && <div className="mb-[3px] text-[14.5px] font-medium text-ink-2">{e.place}</div>}
                  <div className="flex items-center justify-between">
                    <span className="font-mono text-[12px] text-[#6b7a7d]">
                      {hasCoords ? `${e.lat!.toFixed(4)}, ${e.lon!.toFixed(4)}` : 'No coordinates'}
                    </span>
                    {hasCoords && (
                      <span className="text-[11.5px] text-sand">
                        {Math.round(distFromHome(e.lat!, e.lon!)).toLocaleString('en-GB')} km from colony
                      </span>
                    )}
                  </div>
                  {photos && photos.length > 0 && (
                    <button
                      onClick={(ev) => {
                        ev.stopPropagation();
                        setViewingPhotos(photos);
                      }}
                      className="mt-2.5 flex cursor-pointer items-center gap-1.5 rounded-[8px] border border-teal bg-white px-2.5 py-1.5 text-[12px] font-semibold text-teal"
                    >
                      <ImageIcon width={14} height={14} />
                      {photos.length > 1 ? `View photos (${photos.length})` : 'View photo'}
                    </button>
                  )}
                </div>
              );
            })}
          </div>
        </div>
      </div>

      {viewingPhotos && <PhotoModal photos={viewingPhotos} onClose={() => setViewingPhotos(null)} />}
    </div>
  );
}

function Stat({ label, value, accent }: { label: string; value: string; accent?: boolean }) {
  return (
    <div>
      <div className="text-[11px] font-semibold uppercase tracking-[0.1em] text-sand">{label}</div>
      <div className={`mt-[3px] font-mono text-[18px] ${accent ? 'text-rust' : 'text-ink'}`}>{value}</div>
    </div>
  );
}
