import { memo, useEffect, useMemo, useRef, useState } from 'react';
import L from 'leaflet';
import {
  MapContainer,
  Marker,
  Polyline,
  Popup,
  TileLayer,
  useMap,
  useMapEvents,
} from 'react-leaflet';
import type { LatLngExpression } from 'leaflet';
import { FH } from './utils';
import {
  MAX_LEG_ZOOM,
  buildLegs,
  buildTimeline,
  byDate,
  frameAt,
  pointBetween,
  shouldReframe,
} from './journey';

export interface MapPoint {
  id: string;
  date: string;
  lat: number;
  lon: number;
}

const OSM_URL = 'https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png';
const OSM_ATTR = '© OpenStreetMap';

/** Red, pulsing pin used for the active / selected sighting. */
const selectedIcon = L.divIcon({
  className: '',
  iconSize: [22, 22],
  iconAnchor: [11, 11],
  html: `<div style="position:relative;width:22px;height:22px">
    <div style="position:absolute;inset:-9px;border-radius:50%;background:rgba(216,69,42,.3);animation:fh-pulse 1.7s infinite"></div>
    <div style="position:absolute;inset:0;border-radius:50%;background:#d8452a;border:3px solid #f6f0e4;box-shadow:0 2px 9px rgba(0,0,0,.55)"></div>
  </div>`,
});

/** Small dark pin used for non-selected sightings. */
const plainIcon = L.divIcon({
  className: '',
  iconSize: [15, 15],
  iconAnchor: [7.5, 7.5],
  html: `<div style="width:15px;height:15px;border-radius:50%;background:#123844;border:2px solid #f6f0e4;box-shadow:0 1px 5px rgba(0,0,0,.45)"></div>`,
});

const pinFor = (selected: boolean) => (selected ? selectedIcon : plainIcon);

const ROUTE_STYLE = { color: '#2f7d8f', weight: 2, opacity: 0.55, dashArray: '3 7' };
const FIT_PADDING: [number, number] = [55, 55];
const OVERVIEW_ZOOM = 7;

/** Fit the map to a set of points whenever they change. */
function FitBounds({
  points,
  maxZoom = OVERVIEW_ZOOM,
  resetKey = 0,
}: {
  points: LatLngExpression[];
  maxZoom?: number;
  /** Changing it fits the same points again. */
  resetKey?: number;
}) {
  const map = useMap();
  // A cheap positional signature — points is already memoized by the caller, so this only
  // matters when it genuinely changes, but avoids a full JSON.stringify of a potentially
  // hundreds-of-entries coordinate array on every render regardless.
  const sig = useMemo(
    () => points.map((p) => (Array.isArray(p) ? p.join(',') : `${p.lat},${p.lng}`)).join('|'),
    [points],
  );
  useEffect(() => {
    if (points.length === 0) return;
    // Leaflet re-measures a frame after a resize, too late for a fit the same resize asked for.
    map.invalidateSize({ pan: false });
    if (points.length === 1) {
      map.setView(points[0], maxZoom);
    } else {
      map.fitBounds(points as [number, number][], { padding: FIT_PADDING, maxZoom });
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sig, resetKey]);
  return null;
}

/** Ensure the map re-measures after layout (maps in flex/grid containers). */
function InvalidateOnMount() {
  const map = useMap();
  useEffect(() => {
    const t = setTimeout(() => map.invalidateSize(), 0);
    return () => clearTimeout(t);
  }, [map]);
  return null;
}

/* ------------------------------------------------------------------ */
/* Record map — click / drag to place a pin                            */
/* ------------------------------------------------------------------ */

function ClickToPlace({ onPick }: { onPick: (lat: number, lon: number) => void }) {
  // react-leaflet's useMapEvents does map.off(handlers) + map.on(handlers) whenever this object
  // identity changes, so an inline object literal here re-registers the click handler on every
  // render — including every keystroke in a sibling form field that re-renders this component.
  const handlers = useMemo(
    () => ({
      click(e: L.LeafletMouseEvent) {
        // worldCopyJump lets a click land on a wrapped copy of the map, so e.latlng.lng can be
        // outside -180..180 (e.g. 185 instead of -175) — wrap() normalizes it back into range
        // before it's stored, otherwise it's submitted to the backend as-is.
        const wrapped = e.latlng.wrap();
        onPick(wrapped.lat, wrapped.lng);
      },
    }),
    [onPick],
  );
  useMapEvents(handlers);
  return null;
}

function FlyTo({ target }: { target: { lat: number; lon: number } | null }) {
  const map = useMap();
  useEffect(() => {
    if (target) map.flyTo([target.lat, target.lon], 12, { duration: 1.4 });
  }, [target, map]);
  return null;
}

export const RecordMap = memo(function RecordMap({
  lat,
  lon,
  onPick,
  flyTo,
  locked = false,
}: {
  lat: number | null;
  lon: number | null;
  onPick: (lat: number, lon: number) => void;
  flyTo?: { lat: number; lon: number } | null;
  /** Keeps the pin where it is: no clicking or dragging. */
  locked?: boolean;
}) {
  const hasPin = lat !== null && lon !== null;
  const dragEventHandlers = useMemo(
    () => ({
      dragend(e: L.LeafletEvent) {
        // Same wrap-around hazard as ClickToPlace's click handler — the marker can be dragged
        // onto a wrapped copy of the world with worldCopyJump enabled.
        const p = (e.target as L.Marker).getLatLng().wrap();
        onPick(p.lat, p.lng);
      },
    }),
    [onPick],
  );
  return (
    <MapContainer
      center={[46, -6]}
      zoom={4}
      scrollWheelZoom
      worldCopyJump
      className="h-full w-full"
    >
      <InvalidateOnMount />
      <TileLayer url={OSM_URL} attribution={OSM_ATTR} maxZoom={18} />
      {!locked && <ClickToPlace onPick={onPick} />}
      <FlyTo target={flyTo ?? null} />
      {/* Leaflet only reads "draggable" when the marker is created, hence the key. */}
      {hasPin && (
        <Marker
          key={String(locked)}
          position={[lat, lon]}
          icon={selectedIcon}
          draggable={!locked}
          eventHandlers={dragEventHandlers}
        />
      )}
    </MapContainer>
  );
});

/** A still picture of where the pin is, for checking it before sending. */
export function PinPreviewMap({ lat, lon }: { lat: number; lon: number }) {
  return (
    <MapContainer
      center={[lat, lon]}
      zoom={10}
      zoomControl={false}
      dragging={false}
      scrollWheelZoom={false}
      doubleClickZoom={false}
      touchZoom={false}
      boxZoom={false}
      keyboard={false}
      className="h-full w-full"
    >
      <InvalidateOnMount />
      <TileLayer url={OSM_URL} attribution={OSM_ATTR} maxZoom={18} />
      <Marker position={[lat, lon]} icon={selectedIcon} interactive={false} keyboard={false} />
    </MapContainer>
  );
}

/* ------------------------------------------------------------------ */
/* Tracker map — route + sighting markers                              */
/* ------------------------------------------------------------------ */

/** Flies to the selection when it changes. Nothing moves while the journey is playing; `focusKey`
 * asks again for a selection made to interrupt it, which may not have changed. */
function FlyToSelected({
  sighting,
  paused,
  focusKey,
}: {
  sighting: MapPoint | null;
  paused: boolean;
  focusKey: number;
}) {
  const map = useMap();
  useEffect(() => {
    if (!sighting || paused) return;
    map.flyTo([sighting.lat, sighting.lon], Math.max(map.getZoom(), 6), { duration: 0.8 });
    // `paused` is read, not watched: finishing the journey must not move the camera.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sighting, focusKey, map]);
  return null;
}


interface JourneyView {
  path: [number, number][];
  head: [number, number] | null;
  caption: string;
}

/** Plays the route leg by leg. Only this component re-renders on every frame. */
function JourneyAnimation({
  points,
  onReach,
  onFinish,
}: {
  points: MapPoint[];
  onReach: (count: number) => void;
  onFinish: () => void;
}) {
  const map = useMap();
  const [view, setView] = useState<JourneyView | null>(null);
  const finish = useRef(onFinish);

  useEffect(() => {
    finish.current = onFinish;
  }, [onFinish]);

  useEffect(() => {
    const legs = buildLegs(points);
    const timeline = buildTimeline(legs);
    const all = points.map((p): [number, number] => [p.lat, p.lon]);
    let frame = 0;
    let startedAt: number | null = null;
    let currentLeg = -1;
    let overviewShown = false;

    const frameLeg = (index: number) => {
      const { from, to, moves } = legs[index];
      const bounds = L.latLngBounds([from.lat, from.lon], [to.lat, to.lon]);
      const reframe =
        (moves || index === 0) &&
        shouldReframe({
          isFirstLeg: index === 0,
          bothVisible: map.getBounds().contains(bounds),
          currentZoom: map.getZoom(),
          fitZoom: map.getBoundsZoom(bounds, false, L.point(FIT_PADDING).multiplyBy(2)),
        });
      if (!reframe) return;
      map.flyToBounds(bounds, {
        padding: FIT_PADDING,
        maxZoom: MAX_LEG_ZOOM,
        duration: Math.max(timeline.legs[index].frameMs, 200) / 1000,
      });
    };

    const tick = (now: number) => {
      startedAt ??= now;
      const { leg, phase, progress } = frameAt(timeline, now - startedAt);

      if (phase === 'done') {
        // A hidden tab pauses the frames but not the clock, so 'final' may have been skipped.
        if (!overviewShown) map.fitBounds(all, { padding: FIT_PADDING, maxZoom: OVERVIEW_ZOOM });
        onReach(points.length);
        finish.current();
        return;
      }

      const { from, to, dateLabel, elapsed } = legs[leg];
      const caption = elapsed ? `${dateLabel} · ${elapsed}` : dateLabel;

      if (phase === 'final') {
        if (!overviewShown) {
          overviewShown = true;
          onReach(points.length);
          setView({ path: all, head: null, caption });
          map.flyToBounds(all, { padding: FIT_PADDING, maxZoom: OVERVIEW_ZOOM, duration: 1 });
        }
      } else {
        if (leg !== currentLeg) {
          currentLeg = leg;
          onReach(leg + 1);
          frameLeg(leg);
        }
        const head = pointBetween(from, to, progress);
        setView({ path: [...all.slice(0, leg + 1), head], head: phase === 'draw' ? head : null, caption });
      }

      frame = requestAnimationFrame(tick);
    };

    // Not `movestart`: the animation's own camera moves fire it too.
    const container = map.getContainer();
    const inputs = ['pointerdown', 'wheel', 'keydown'] as const;
    const stopListening = () => inputs.forEach((type) => container.removeEventListener(type, interrupt, true));
    function interrupt() {
      stopListening();
      cancelAnimationFrame(frame);
      map.stop();
      onReach(points.length);
      finish.current();
    }

    const begin = () => {
      inputs.forEach((type) => container.addEventListener(type, interrupt, true));
      frame = requestAnimationFrame(tick);
    };

    onReach(1);
    let observer: IntersectionObserver | null = null;
    if (typeof IntersectionObserver === 'undefined') {
      begin();
    } else {
      observer = new IntersectionObserver(
        ([entry]) => {
          if (entry.intersectionRatio < 0.5) return;
          observer?.disconnect();
          begin();
        },
        { threshold: 0.5 },
      );
      observer.observe(container);
    }

    return () => {
      observer?.disconnect();
      stopListening();
      cancelAnimationFrame(frame);
    };
  }, [points, map, onReach]);

  if (!view) return null;

  return (
    <>
      <Polyline positions={view.path} pathOptions={ROUTE_STYLE} />
      {view.head && <Marker position={view.head} icon={selectedIcon} interactive={false} keyboard={false} />}
      <div className="pointer-events-none absolute bottom-3 left-3 z-[1000] rounded-lg bg-cream px-3 py-1.5 font-mono text-[13px] text-ink shadow-md">
        {view.caption}
      </div>
    </>
  );
}

/** A single sighting marker with its own memoized eventHandlers — an inline object literal on
 * <Marker eventHandlers={{...}}> would otherwise get a new identity on every re-render of the
 * parent TrackerMap (e.g. every time a different sighting is selected), and react-leaflet
 * tears down and re-registers the marker's click listener whenever that object's identity
 * changes (same class of bug ClickToPlace above and RecordMap's dragEventHandlers avoid). */
function SightingMarker({
  sighting,
  selected,
  onSelect,
}: {
  sighting: MapPoint;
  selected: boolean;
  onSelect: (id: string) => void;
}) {
  const eventHandlers = useMemo(() => ({ click: () => onSelect(sighting.id) }), [onSelect, sighting.id]);
  return (
    <Marker
      position={[sighting.lat, sighting.lon]}
      icon={pinFor(selected)}
      zIndexOffset={selected ? 1000 : 0}
      eventHandlers={eventHandlers}
    />
  );
}

export function TrackerMap({
  ring,
  sightings,
  selectedId,
  onSelect,
  journey,
  focusKey = 0,
  resetKey = 0,
}: {
  ring: string;
  sightings: MapPoint[];
  selectedId: string | null;
  onSelect: (id: string) => void;
  journey?: { playing: boolean; onFinish: () => void };
  focusKey?: number;
  resetKey?: number;
}) {
  const ordered = useMemo(() => byDate(sightings), [sightings]);
  const points = useMemo<LatLngExpression[]>(
    () => ordered.map((s) => [s.lat, s.lon]),
    [ordered],
  );
  const selected = sightings.find((s) => s.id === selectedId) ?? null;
  const playing = journey?.playing ?? false;
  const [reached, setReached] = useState(1);
  const unreached = new Set(playing ? ordered.slice(reached).map((s) => s.id) : []);

  return (
    <MapContainer
      key={ring}
      center={[FH.lat, FH.lon]}
      zoom={4}
      worldCopyJump
      className="h-full w-full"
    >
      <InvalidateOnMount />
      <TileLayer url={OSM_URL} attribution={OSM_ATTR} maxZoom={18} />
      {!playing && points.length > 1 && <Polyline positions={points} pathOptions={ROUTE_STYLE} />}
      {sightings
        .filter((s) => !unreached.has(s.id))
        .map((s) => (
          <SightingMarker key={s.id} sighting={s} selected={s.id === selectedId} onSelect={onSelect} />
        ))}
      <FitBounds points={points} resetKey={resetKey} />
      {journey?.playing && (
        <JourneyAnimation points={ordered} onReach={setReached} onFinish={journey.onFinish} />
      )}
      <FlyToSelected sighting={selected} paused={playing} focusKey={focusKey} />
    </MapContainer>
  );
}

/* ------------------------------------------------------------------ */
/* Admin overview map — latest re-sightings                            */
/* ------------------------------------------------------------------ */

export interface AdminMapPoint {
  id: string | number;
  lat: number;
  lon: number;
  title?: string | null;
  subtitle?: string | null;
}

export function AdminMap({ points }: { points: AdminMapPoint[] }) {
  const coords = useMemo<LatLngExpression[]>(
    () => points.map((p) => [p.lat, p.lon]),
    [points],
  );
  return (
    <MapContainer center={[46, -6]} zoom={3} scrollWheelZoom={false} className="h-full w-full">
      <InvalidateOnMount />
      <TileLayer url={OSM_URL} attribution={OSM_ATTR} maxZoom={18} />
      {points.map((p) => (
        <Marker key={p.id} position={[p.lat, p.lon]} icon={plainIcon}>
          {(p.title || p.subtitle) && (
            <Popup>
              {p.title && <b>{p.title}</b>}
              {p.title && p.subtitle && <br />}
              {p.subtitle}
            </Popup>
          )}
        </Marker>
      ))}
      <FitBounds points={coords} maxZoom={6} />
    </MapContainer>
  );
}
