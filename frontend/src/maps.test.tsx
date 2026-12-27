import { act, fireEvent, render } from '@testing-library/react';
import L from 'leaflet';
import { afterEach, beforeEach, describe, expect, it, vi, type MockInstance } from 'vitest';
import { TrackerMap, type MapPoint } from './maps';

const RINGED: MapPoint = { id: 'original', date: '2024-06-01T00:00:00Z', lat: 51.376, lon: -3.122 };
const WINTER: MapPoint = { id: 'spot-1', date: '2025-01-10T00:00:00Z', lat: 36.72, lon: -4.42 };
const SPRING: MapPoint = { id: 'spot-2', date: '2025-04-02T00:00:00Z', lat: 43.54, lon: -5.65 };

let addLayer: MockInstance<L.Map['addLayer']>;
let fitBounds: MockInstance<L.Map['fitBounds']>;
let flyTo: MockInstance<L.Map['flyTo']>;
let flyToBounds: MockInstance<L.Map['flyToBounds']>;

// Leaflet sizes the map from its container, which jsdom always reports as zero by zero.
beforeEach(() => {
  vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(800);
  vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockReturnValue(600);
  addLayer = vi.spyOn(L.Map.prototype, 'addLayer');
  fitBounds = vi.spyOn(L.Map.prototype, 'fitBounds');
  flyTo = vi.spyOn(L.Map.prototype, 'flyTo');
  flyToBounds = vi.spyOn(L.Map.prototype, 'flyToBounds');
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

  it('starts the route at the ringing when a sighting has no date', () => {
    render(
      <TrackerMap
        ring="J64"
        sightings={[RINGED, { ...SPRING, date: '0001-01-01T00:00:00' }, WINTER]}
        selectedId={null}
        onSelect={() => {}}
      />,
    );

    expect(drawnLine().map((p) => p.lat)).toEqual([RINGED.lat, SPRING.lat, WINTER.lat]);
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

  it('measures a resized container before fitting again', () => {
    const element = (resetKey: number) => (
      <TrackerMap
        ring="J64"
        sightings={[SPRING, RINGED, WINTER]}
        selectedId={null}
        onSelect={() => {}}
        resetKey={resetKey}
      />
    );
    const { rerender } = render(element(0));
    vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(400);

    rerender(element(1));

    expect(fitBounds).toHaveBeenCalledTimes(2);
    expect((fitBounds.mock.contexts[1] as L.Map).getSize().x).toBe(400);
  });
});

const ALL = [RINGED, WINTER, SPRING].map((p) => [p.lat, p.lon]);

function playMap(selectedId: string | null = null) {
  const onFinish = vi.fn();
  const element = (playing: boolean, selected = selectedId, focusKey = 0) => (
    <TrackerMap
      ring="J64"
      sightings={[SPRING, RINGED, WINTER]}
      selectedId={selected}
      onSelect={() => {}}
      journey={{ playing, onFinish }}
      focusKey={focusKey}
    />
  );
  const view = render(element(true));
  return { ...view, onFinish, element };
}

const advance = (ms: number) =>
  act(() => {
    vi.advanceTimersByTime(ms);
  });
const sightingPins = (container: HTMLElement) =>
  container.querySelectorAll('.leaflet-marker-icon.leaflet-interactive').length;
const flownToSelection = () => flyTo.mock.calls.filter(([, , options]) => options?.duration === 0.8);

describe('TrackerMap journey', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('draws the legs one by one', () => {
    const { container } = playMap();

    advance(100);
    expect(drawnLine()).toHaveLength(2);
    expect(sightingPins(container)).toBe(1);

    advance(1600);
    expect(drawnLine()).toHaveLength(3);
    expect(sightingPins(container)).toBe(2);
  });

  it('frames both points of the leg before drawing it', () => {
    playMap();

    advance(50);

    const [bounds, options] = flyToBounds.mock.calls[0];
    expect(L.latLngBounds(bounds as L.LatLngBoundsLiteral).contains([WINTER.lat, WINTER.lon])).toBe(true);
    expect(options).toMatchObject({ maxZoom: 10 });
  });

  it('shows the date and elapsed time of each leg', () => {
    const { container } = playMap();

    advance(100);
    expect(container).toHaveTextContent('10/01/2025 · 223 days later');

    advance(1600);
    expect(container).toHaveTextContent('02/04/2025 · 82 days later');
  });

  it('ends on the whole journey and stops', () => {
    const { onFinish } = playMap();

    advance(20_000);

    expect(flyToBounds).toHaveBeenLastCalledWith(ALL, expect.objectContaining({ maxZoom: 7 }));
    expect(onFinish).toHaveBeenCalledTimes(1);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('shows the whole journey when a hidden tab skips the ending', () => {
    const frames: FrameRequestCallback[] = [];
    vi.stubGlobal('requestAnimationFrame', (callback: FrameRequestCallback) => frames.push(callback));
    const { onFinish } = playMap();
    const runFrame = (now: number) => act(() => frames.shift()!(now));
    runFrame(0);
    runFrame(100);
    fitBounds.mockClear();

    runFrame(60_000);

    expect(fitBounds).toHaveBeenCalledExactlyOnceWith(ALL, { padding: [55, 55], maxZoom: 7 });
    expect(onFinish).toHaveBeenCalledTimes(1);
    expect(frames).toHaveLength(0);
  });

  it('does not fly to the initial selection after playing', () => {
    const { rerender, element } = playMap('spot-1');

    advance(20_000);
    rerender(element(false));

    expect(flownToSelection()).toHaveLength(0);
  });

  it('completes the route when the map is touched', () => {
    const { container, onFinish } = playMap();
    advance(100);

    fireEvent.pointerDown(container.querySelector('.leaflet-container')!);

    advance(20_000);
    expect(onFinish).toHaveBeenCalledTimes(1);
    expect(flyToBounds).toHaveBeenCalledTimes(1);
  });

  it('leaves the camera where the visitor put it', () => {
    const stop = vi.spyOn(L.Map.prototype, 'stop');
    const { container, rerender, element } = playMap('spot-1');
    advance(100);
    const moves = flyToBounds.mock.calls.length;

    fireEvent.wheel(container.querySelector('.leaflet-container')!);
    rerender(element(false));
    advance(5000);

    expect(stop).toHaveBeenCalled();
    expect(flyToBounds).toHaveBeenCalledTimes(moves);
    expect(flownToSelection()).toHaveLength(0);
  });

  it('flies to an entry chosen while playing', () => {
    const { rerender, element } = playMap('spot-1');
    advance(100);

    rerender(element(false, 'spot-1', 1));

    expect(flownToSelection()).toHaveLength(1);
  });

  it('cancels pending frames on unmount', () => {
    const { unmount } = playMap();
    advance(100);

    unmount();
    advance(20_000);

    expect(flyToBounds).toHaveBeenCalledTimes(1);
  });

  it('waits until the map is visible', () => {
    stubVisibility();
    const { container } = playMap();

    advance(5000);

    expect(flyToBounds).not.toHaveBeenCalled();
    expect(sightingPins(container)).toBe(1);
  });

  it('starts once half the map is on screen', () => {
    const show = stubVisibility();
    playMap();

    act(() => show(0.4));
    advance(100);
    expect(flyToBounds).not.toHaveBeenCalled();

    act(() => show(0.5));
    advance(100);
    expect(flyToBounds).toHaveBeenCalledTimes(1);
  });
});

/** Stands in for IntersectionObserver, which jsdom does not implement. */
function stubVisibility() {
  let report: IntersectionObserverCallback;
  vi.stubGlobal(
    'IntersectionObserver',
    class {
      constructor(callback: IntersectionObserverCallback) {
        report = callback;
      }
      observe() {}
      disconnect() {}
    },
  );
  return (intersectionRatio: number) =>
    report([{ intersectionRatio } as IntersectionObserverEntry], {} as IntersectionObserver);
}
