import { describe, expect, it } from 'vitest';
import { buildLegs, formatElapsed } from './journey';

const RINGED = { date: '2024-06-01T00:00:00Z', lat: 51.376, lon: -3.122 };
const WINTER = { date: '2025-01-10T00:00:00Z', lat: 36.72, lon: -4.42 };
const SPRING = { date: '2025-04-02T00:00:00Z', lat: 43.54, lon: -5.65 };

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
});

describe('formatElapsed', () => {
  it('formats the elapsed time', () => {
    expect(formatElapsed('2025-01-01T00:00:00Z', '2025-01-01T12:00:00Z')).toBe('Same day');
    expect(formatElapsed('2025-01-01T00:00:00Z', '2025-01-02T00:00:00Z')).toBe('1 day later');
    expect(formatElapsed('2025-01-01T00:00:00Z', '2025-05-23T00:00:00Z')).toBe('142 days later');
  });

  it('omits the elapsed time when a date is missing', () => {
    expect(formatElapsed('', '2025-01-02T00:00:00Z')).toBeNull();
  });
});
