import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { BirdRecordPage } from './BirdRecordPage';
import type { BirdRecordDto, SightingDto } from '../services/api';

vi.mock('../maps', () => ({
  TrackerMap: ({ selectedId }: { selectedId: string | null }) => <div data-testid="selected">{selectedId ?? 'none'}</div>,
}));

function sighting(spotId: number, placeName: string): SightingDto {
  return {
    spotId,
    sightedDateUtc: `2026-01-0${spotId}T00:00:00Z`,
    sightedDateDisplay: `0${spotId}/01/2026`,
    submissionDateUtc: null,
    latitude: 51.3,
    longitude: -3.1,
    status: 'Alive',
    placeName,
    gridRef: null,
    age: null,
  };
}

const record: BirdRecordDto = {
  bird: {
    publicId: '0123456789abcdef',
    species: 'Herring Gull',
    sex: null,
    alive: true,
    age: null,
    colourRingCode: 'J64',
    colourRingColour: 'Orange',
    colourRingPosition: null,
    latitude: null,
    longitude: null,
    gridRef: null,
    placeName: null,
    ringedDateUtc: null,
    ringedDateDisplay: null,
  },
  sightings: [sighting(1, 'Cardiff'), sighting(2, 'Barry')],
  photos: [],
};

const page = (selectedSpotId: number | null) => (
  <MemoryRouter>
    <BirdRecordPage record={record} newSpotId={null} selectedSpotId={selectedSpotId} />
  </MemoryRouter>
);

const selected = () => screen.getByTestId('selected').textContent;

describe('BirdRecordPage selection', () => {
  it('starts on the requested sighting', () => {
    render(page(1));

    expect(selected()).toBe('spot-1');
  });

  it('follows the requested sighting when it changes', () => {
    const { rerender } = render(page(1));

    rerender(page(2));

    expect(selected()).toBe('spot-2');
  });

  it('keeps a manual selection until the requested sighting changes', async () => {
    const user = userEvent.setup();
    const { rerender } = render(page(1));

    await user.click(screen.getByText('Barry'));
    rerender(page(1));

    expect(selected()).toBe('spot-2');
  });

  it('keeps the current selection when no sighting is requested any more', () => {
    const { rerender } = render(page(2));

    rerender(page(null));

    expect(selected()).toBe('spot-2');
  });
});
