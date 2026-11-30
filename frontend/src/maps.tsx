import { memo, useEffect, useMemo } from 'react';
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

/** Fit the map to a set of points whenever they change. */
function FitBounds({ points, maxZoom = 7 }: { points: LatLngExpression[]; maxZoom?: number }) {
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
    if (points.length === 1) {
      map.setView(points[0], maxZoom);
    } else {
      map.fitBounds(points as [number, number][], { padding: [55, 55], maxZoom });
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sig]);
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

function FlyToSelected({ sighting }: { sighting: MapPoint | null }) {
  const map = useMap();
  useEffect(() => {
    if (!sighting) return;
    map.flyTo([sighting.lat, sighting.lon], Math.max(map.getZoom(), 6), { duration: 0.8 });
  }, [sighting, map]);
  return null;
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
}: {
  ring: string;
  sightings: MapPoint[];
  selectedId: string | null;
  onSelect: (id: string) => void;
}) {
  const ordered = useMemo(
    () => [...sightings].sort((a, b) => a.date.localeCompare(b.date)),
    [sightings],
  );
  const points = useMemo<LatLngExpression[]>(
    () => ordered.map((s) => [s.lat, s.lon]),
    [ordered],
  );
  const selected = sightings.find((s) => s.id === selectedId) ?? null;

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
      {points.length > 1 && (
        <Polyline
          positions={points}
          pathOptions={{ color: '#2f7d8f', weight: 2, opacity: 0.55, dashArray: '3 7' }}
        />
      )}
      {sightings.map((s) => (
        <SightingMarker key={s.id} sighting={s} selected={s.id === selectedId} onSelect={onSelect} />
      ))}
      <FitBounds points={points} />
      <FlyToSelected sighting={selected} />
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
