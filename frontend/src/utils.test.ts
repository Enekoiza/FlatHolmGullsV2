import { describe, expect, it } from 'vitest';
import { parseCoordinates } from './utils';

describe('parseCoordinates', () => {
  it('parses decimal coordinates', () => {
    expect(parseCoordinates('51.3783, -3.1206')).toEqual({ lat: 51.3783, lon: -3.1206 });
  });

  it('parses DMS coordinates', () => {
    const result = parseCoordinates(`40°38'49.0"N 8°45'26.0"W`);
    expect(result).not.toBeNull();
    expect(result!.lat).toBeCloseTo(40.6469, 4);
    expect(result!.lon).toBeCloseTo(-8.7572, 4);
  });

  it('rejects a longitude outside -180..180', () => {
    expect(parseCoordinates('51.3783, 356.879')).toBeNull();
  });

  it('rejects DMS minutes/seconds of 60 or more', () => {
    expect(parseCoordinates(`10°99'99"N 8°45'26.0"W`)).toBeNull();
  });

  it('rejects text matching neither format', () => {
    expect(parseCoordinates('not a coordinate')).toBeNull();
  });
});
