import { render } from '@testing-library/react';
import L from 'leaflet';
import { afterEach, beforeEach, describe, expect, it, vi, type MockInstance } from 'vitest';
import { TrackerMap, type MapPoint } from './maps';

const RINGED: MapPoint = { id: 'original', date: '2024-06-01T00:00:00Z', lat: 51.376, lon: -3.122 };
const WINTER: MapPoint = { id: 'spot-1', date: '2025-01-10T00:00:00Z', lat: 36.72, lon: -4.42 };
const SPRING: MapPoint = { id: 'spot-2', date: '2025-04-02T00:00:00Z', lat: 43.54, lon: -5.65 };

let addLayer: MockInstance<L.Map['addLayer']>;
let fitBounds: MockInstance<L.Map['fitBounds']>;
let flyTo: MockInstance<L.Map['flyTo']>;

// Leaflet sizes the map from its container, which jsdom always reports as zero by zero.
beforeEach(() => {
  vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(800);
  vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockReturnValue(600);
  addLayer = vi.spyOn(L.Map.prototype, 'addLayer');
  fitBounds = vi.spyOn(L.Map.prototype, 'fitBounds');
  flyTo = vi.spyOn(L.Map.prototype, 'flyTo');
});

afterEach(() => {
  vi.restoreAllMocks();
});

const drawnLine = () =>
  addLayer.mock.calls
    .map(([layer]) => layer)
    .filter((layer): layer is L.Polyline => layer instanceof L.Polyline)
    .at(-1)
    ?.getLatLngs() as L.LatLng[];

function renderMap(selectedId: string | null = null) {
  return render(
    <TrackerMap ring="J64" sightings={[SPRING, RINGED, WINTER]} selectedId={selectedId} onSelect={() => {}} />,
  );
}

describe('TrackerMap static view', () => {
  it('draws the whole route in date order', () => {
    renderMap();

    expect(drawnLine().map((p) => p.lat)).toEqual([RINGED.lat, WINTER.lat, SPRING.lat]);
  });

  it('fits every sighting', () => {
    renderMap();

    expect(fitBounds).toHaveBeenCalledWith(
      [
        [RINGED.lat, RINGED.lon],
        [WINTER.lat, WINTER.lon],
        [SPRING.lat, SPRING.lon],
      ],
      { padding: [55, 55], maxZoom: 7 },
    );
  });

  it('flies to the selected sighting', () => {
    renderMap('spot-1');

    expect(flyTo).toHaveBeenCalledWith([WINTER.lat, WINTER.lon], expect.any(Number), { duration: 0.8 });
  });
});
