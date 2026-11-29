import { render } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { SightingsMap } from './SightingsMap';

const { sightings } = vi.hoisted(() => ({ sightings: [] as [number, number, string][] }));

vi.mock('../data/sightings2025', () => ({ sightings2025: sightings }));

// Leaflet sizes the map from its container, which jsdom always reports as zero by zero.
beforeEach(() => {
  vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(800);
  vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockReturnValue(600);
});

afterEach(() => {
  sightings.length = 0;
  vi.restoreAllMocks();
});

function renderMap(points: [number, number, string][]) {
  sightings.push(...points);
  const { container } = render(<SightingsMap />);
  return {
    clusters: [...container.querySelectorAll('.marker-cluster')],
    markers: [...container.querySelectorAll('.leaflet-marker-icon:not(.marker-cluster)')],
  };
}

describe('SightingsMap', () => {
  it('groups nearby sightings into a cluster', () => {
    const { clusters, markers } = renderMap([
      [51.38, -3.12, 'AAA'],
      [51.38001, -3.12001, 'BBB'],
      [40.0, -8.0, 'CCC'],
    ]);

    expect(clusters.map((cluster) => cluster.textContent)).toEqual(['2']);
    expect(markers).toHaveLength(1);
  });

  it('renders a marker per sighting when they are far enough apart', () => {
    const { clusters, markers } = renderMap([
      [51.38, -3.12, 'AAA'],
      [40.0, -8.0, 'CCC'],
    ]);

    expect(clusters).toHaveLength(0);
    expect(markers).toHaveLength(2);
  });
});
