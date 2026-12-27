import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  buildLegs,
  buildTimeline,
  byDate,
  formatElapsed,
  frameAt,
  pointBetween,
  shouldReframe,
} from './journey';

const RINGED = { date: '2024-06-01T00:00:00Z', lat: 51.376, lon: -3.122 };
const WINTER = { date: '2025-01-10T00:00:00Z', lat: 36.72, lon: -4.42 };
const SPRING = { date: '2025-04-02T00:00:00Z', lat: 43.54, lon: -5.65 };

describe('byDate', () => {
  it('orders by calendar day and keeps the given order within a day', () => {
    const afternoon = { date: '2025-06-01T14:30:00Z' };
    const midnight = { date: '2025-06-01T00:00:00Z' };
    const earlier = { date: '2025-05-31T23:00:00Z' };
    const zero = { date: '0001-01-01T00:00:00' };
    const empty = { date: '' };

    expect(byDate([afternoon, midnight, earlier, zero, empty])).toEqual([
      empty,
      zero,
      earlier,
      afternoon,
      midnight,
    ]);
  });

  it('keeps an undated sighting after the ringing', () => {
    const points = [
      { id: 'original', date: '2024-06-01T14:30:00Z' },
      { id: 'spot-1', date: '0001-01-01T00:00:00' },
      { id: 'spot-2', date: '2025-01-10T00:00:00Z' },
    ];

    const ordered = byDate(points);

    expect(ordered.map((p) => p.id)).toEqual(['original', 'spot-1', 'spot-2']);
    expect(byDate(ordered).map((p) => p.id)).toEqual(['original', 'spot-1', 'spot-2']);
  });

  it('keeps an undated ringing first', () => {
    for (const date of ['', '0001-01-01T00:00:00']) {
      const points = [
        { id: 'original', date },
        { id: 'spot-1', date: '0001-01-01T00:00:00' },
        { id: 'spot-2', date: '2025-01-10T00:00:00Z' },
      ];

      expect(byDate(points).map((p) => p.id)).toEqual(['original', 'spot-1', 'spot-2']);
    }
  });

  it('leaves a sighting dated before the ringing first', () => {
    const points = [
      { id: 'original', date: '2024-06-01T00:00:00Z' },
      { id: 'spot-1', date: '2024-05-01T00:00:00Z' },
    ];

    expect(byDate(points).map((p) => p.id)).toEqual(['spot-1', 'original']);
  });
});

describe('buildLegs', () => {
  it('builds legs in date order', () => {
    const legs = buildLegs([SPRING, RINGED, WINTER]);

    expect(legs.map((leg) => [leg.from, leg.to])).toEqual([
      [RINGED, WINTER],
      [WINTER, SPRING],
    ]);
    expect(legs[0]).toMatchObject({ dateLabel: '10/01/2025', elapsed: '223 days later', moves: true });
  });

  it('returns no legs for fewer than two points', () => {
    expect(buildLegs([RINGED])).toEqual([]);
    expect(buildLegs([])).toEqual([]);
  });

  it('marks a leg without movement', () => {
    const [leg] = buildLegs([RINGED, { ...RINGED, date: WINTER.date }]);

    expect(leg.moves).toBe(false);
  });

  it('labels a leg that ends on a missing date', () => {
    const legs = buildLegs([
      { ...RINGED, date: '' },
      { ...WINTER, date: '0001-01-01T00:00:00' },
    ]);

    expect(legs).toHaveLength(1);
    expect(legs[0]).toMatchObject({ dateLabel: 'Date unknown', elapsed: null });
  });

  it('keeps the date when the leg starts on a missing one', () => {
    const legs = buildLegs([{ ...RINGED, date: '0001-01-01T00:00:00' }, WINTER]);

    expect(legs).toHaveLength(1);
    expect(legs[0]).toMatchObject({ dateLabel: '10/01/2025', elapsed: null });
  });

  it('goes from the ringing to an undated sighting', () => {
    const legs = buildLegs([
      { ...RINGED, id: 'original' },
      { ...SPRING, id: 'spot-1', date: '0001-01-01T00:00:00' },
      { ...WINTER, id: 'spot-2' },
    ]);

    expect(legs).toHaveLength(2);
    expect(legs[0].from.id).toBe('original');
    expect(legs[0].to.id).toBe('spot-1');
    expect(legs[0]).toMatchObject({ dateLabel: 'Date unknown', elapsed: null });
    expect(legs[1].to.id).toBe('spot-2');
    expect(legs[1]).toMatchObject({ dateLabel: '10/01/2025', elapsed: null });
  });
});

describe('formatElapsed', () => {
  afterEach(() => vi.unstubAllEnvs());

  it('counts calendar days across a clock change', () => {
    vi.stubEnv('TZ', 'Europe/London');

    expect(formatElapsed('2025-03-30T00:00:00', '2025-03-31T00:00:00')).toBe('1 day later');
  });

  it('ignores the time of day', () => {
    expect(formatElapsed('2025-06-01T14:30:00', '2025-06-11T00:00:00')).toBe('10 days later');
  });

  it('omits the elapsed time for a legacy zero date', () => {
    expect(formatElapsed('0001-01-01T00:00:00', '2025-01-02T00:00:00')).toBeNull();
  });

  it('formats the elapsed time', () => {
    expect(formatElapsed('2025-01-01T00:00:00Z', '2025-01-01T12:00:00Z')).toBe('Same day');
    expect(formatElapsed('2025-01-01T00:00:00Z', '2025-01-02T00:00:00Z')).toBe('1 day later');
    expect(formatElapsed('2025-01-01T00:00:00Z', '2025-05-23T00:00:00Z')).toBe('142 days later');
  });

  it('omits the elapsed time when a date is missing', () => {
    expect(formatElapsed('', '2025-01-02T00:00:00Z')).toBeNull();
  });
});

const manyLegs = (count: number) =>
  buildLegs(
    Array.from({ length: count + 1 }, (_, i) => ({
      date: `2025-01-${String(i + 1).padStart(2, '0')}T00:00:00Z`,
      lat: 40 + i / 10,
      lon: -4,
    })),
  );

describe('buildTimeline', () => {
  it('caps a long journey at 15 seconds', () => {
    expect(buildTimeline(manyLegs(25)).total).toBeLessThanOrEqual(15_000);
  });

  it('frames before drawing', () => {
    const timeline = buildTimeline(manyLegs(2));

    expect(frameAt(timeline, 0)).toEqual({ leg: 0, phase: 'frame', progress: 0 });
    expect(frameAt(timeline, timeline.legs[0].frameMs)).toEqual({ leg: 0, phase: 'draw', progress: 0 });
  });

  it('interpolates the line within a leg', () => {
    const timeline = buildTimeline(manyLegs(2));
    const { frameMs, drawMs } = timeline.legs[0];

    expect(frameAt(timeline, frameMs + drawMs / 2)).toEqual({ leg: 0, phase: 'draw', progress: 0.5 });
    const head = pointBetween(RINGED, WINTER, 0.5);
    expect(head[1]).toBeCloseTo((RINGED.lon + WINTER.lon) / 2);
    expect(head[0]).toBeGreaterThan(WINTER.lat);
    expect(head[0]).toBeLessThan(RINGED.lat);
  });

  it('finishes on the whole journey', () => {
    const timeline = buildTimeline(manyLegs(2));

    expect(frameAt(timeline, timeline.finalStart)).toMatchObject({ leg: 1, phase: 'final' });
    expect(frameAt(timeline, timeline.total)).toMatchObject({ leg: 1, phase: 'done' });
  });
});

describe('shouldReframe', () => {
  const view = { isFirstLeg: false, bothVisible: true, currentZoom: 6, fitZoom: 7 };

  it('always frames the first leg', () => {
    expect(shouldReframe({ ...view, isFirstLeg: true })).toBe(true);
  });

  it('keeps the camera when both points are clearly visible', () => {
    expect(shouldReframe(view)).toBe(false);
  });

  it('reframes when a point is out of view', () => {
    expect(shouldReframe({ ...view, bothVisible: false })).toBe(true);
  });

  it('reframes when the leg would look tiny', () => {
    expect(shouldReframe({ ...view, fitZoom: 8 })).toBe(true);
  });

  it('limits the zoom for nearby points', () => {
    expect(shouldReframe({ ...view, currentZoom: 9, fitZoom: 18 })).toBe(false);
  });
});
