import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { BirdRecordPage } from './BirdRecordPage';
import { saveJourneyPreference } from '../services/journey-preference';
import { byDate } from '../journey';
import type { BirdRecordDto, SightingDto } from '../services/api';

vi.mock('../maps', () => ({
  TrackerMap: ({
    sightings,
    selectedId,
    journey,
    focusKey,
    resetKey,
  }: {
    sightings: { id: string; date: string }[];
    selectedId: string | null;
    journey?: { playing: boolean; onFinish: () => void };
    focusKey?: number;
    resetKey?: number;
  }) => (
    <>
      <div data-testid="route">{byDate(sightings).map((s) => s.id).join(' ')}</div>
      <div data-testid="selected">{selectedId ?? 'none'}</div>
      <div data-testid="map">{`${journey?.playing ? 'playing' : 'static'} focus:${focusKey} reset:${resetKey}`}</div>
      <button type="button" onClick={journey?.onFinish}>
        finish
      </button>
    </>
  ),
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

describe('BirdRecordPage journey', () => {
  // The preference outlives a test, in storage and in the module's fallback.
  beforeEach(() => {
    saveJourneyPreference(true);
  });

  const map = () => screen.getByTestId('map').textContent;
  const toggle = () => screen.getByRole('switch', { name: 'Animate journey' });

  it('plays when the record opens', () => {
    render(page(null));

    expect(map()).toContain('playing');
    expect(toggle()).toBeChecked();
  });

  it('does not show a note about the lines', () => {
    render(page(null));

    expect(screen.queryByText(/actual flight path/)).not.toBeInTheDocument();
  });

  it('turns the animation off and remembers it', async () => {
    const user = userEvent.setup();
    const first = render(page(null));

    await user.click(toggle());
    first.unmount();
    render(page(null));

    expect(map()).toContain('static');
    expect(toggle()).not.toBeChecked();
  });

  it('restores the static view when switched off', async () => {
    const user = userEvent.setup();
    render(page(null));

    await user.click(toggle());

    expect(map()).toBe('static focus:0 reset:1');
  });

  it('plays again when switched on', async () => {
    const user = userEvent.setup();
    render(page(null));
    await user.click(screen.getByText('finish'));
    expect(map()).toContain('static');

    await user.click(toggle());
    await user.click(toggle());

    expect(map()).toContain('playing');
  });

  it('stops when a history entry is chosen', async () => {
    const user = userEvent.setup();
    render(page(1));

    await user.click(screen.getByText('Cardiff'));

    expect(map()).toBe('static focus:1 reset:0');
  });

  it('hides the switch with fewer than two located sightings', () => {
    render(
      <MemoryRouter>
        <BirdRecordPage record={{ ...record, sightings: [sighting(1, 'Cardiff')] }} newSpotId={null} />
      </MemoryRouter>,
    );

    expect(map()).toContain('static');
    expect(screen.queryByRole('switch')).not.toBeInTheDocument();
  });

  it('starts at the ringing when a sighting has the same date and time', () => {
    const sameTime = sighting(1, 'Cardiff');
    const bird = {
      ...record.bird,
      latitude: 51.376,
      longitude: -3.122,
      ringedDateUtc: sameTime.sightedDateUtc,
    };

    render(
      <MemoryRouter>
        <BirdRecordPage record={{ ...record, bird, sightings: [sameTime] }} newSpotId={null} />
      </MemoryRouter>,
    );

    expect(screen.getByTestId('route')).toHaveTextContent('original spot-1');
    expect(screen.getAllByText(/^(Original Capture|Resighting)$/).map((l) => l.textContent)).toEqual([
      'Resighting',
      'Original Capture',
    ]);
  });

  it('starts at the ringing when it is later in the day than the sightings', () => {
    const midnight = sighting(1, 'Cardiff');
    const morning = { ...sighting(2, 'Barry'), sightedDateUtc: '2026-01-01T09:00:00Z' };
    const bird = {
      ...record.bird,
      latitude: 51.376,
      longitude: -3.122,
      ringedDateUtc: '2026-01-01T14:30:00Z',
    };

    render(
      <MemoryRouter>
        <BirdRecordPage record={{ ...record, bird, sightings: [midnight, morning] }} newSpotId={null} />
      </MemoryRouter>,
    );

    expect(screen.getByTestId('route')).toHaveTextContent('original spot-1 spot-2');
  });

  it('starts at the ringing when a sighting has no date', () => {
    const undated = { ...sighting(1, 'Cardiff'), sightedDateUtc: '0001-01-01T00:00:00', sightedDateDisplay: '—' };
    const bird = {
      ...record.bird,
      latitude: 51.376,
      longitude: -3.122,
      ringedDateUtc: '2025-06-01T00:00:00Z',
    };

    render(
      <MemoryRouter>
        <BirdRecordPage record={{ ...record, bird, sightings: [undated, sighting(2, 'Barry')] }} newSpotId={null} />
      </MemoryRouter>,
    );

    expect(screen.getByTestId('route')).toHaveTextContent('original spot-1 spot-2');
    expect(screen.getAllByText(/^(Original Capture|Resighting)$/).map((l) => l.textContent)).toEqual([
      'Resighting',
      'Resighting',
      'Original Capture',
    ]);
  });
});

const smallScreen = () =>
  vi
    .spyOn(window, 'matchMedia')
    .mockImplementation(
      (query) =>
        ({
          matches: query.includes('max-width'),
          media: query,
          addEventListener: () => {},
          removeEventListener: () => {},
        }) as unknown as MediaQueryList,
    );

describe('BirdRecordPage on small screens', () => {
  const scroll = vi.fn();

  beforeEach(() => {
    saveJourneyPreference(true);
    scroll.mockClear();
    HTMLElement.prototype.scrollIntoView = scroll;
    smallScreen();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('shows the static map without a switch on small screens', () => {
    render(page(null));

    expect(screen.getByTestId('map').textContent).toContain('static');
    expect(screen.queryByRole('switch')).not.toBeInTheDocument();
    expect(scroll).not.toHaveBeenCalled();
  });

  it('scrolls to the map when an entry is chosen on small screens', async () => {
    const user = userEvent.setup();
    render(page(null));

    await user.click(screen.getByText('Cardiff'));

    expect(scroll).toHaveBeenCalledWith({ behavior: 'smooth', block: 'start' });
  });
});

describe('BirdRecordPage when the screen becomes small', () => {
  const map = () => screen.getByTestId('map').textContent;
  let resizeTo: (small: boolean) => void;

  beforeEach(() => {
    saveJourneyPreference(true);
    HTMLElement.prototype.scrollIntoView = vi.fn();
    let matches = false;
    const listeners = new Set<() => void>();
    vi.spyOn(window, 'matchMedia').mockImplementation(
      (query) =>
        ({
          matches,
          media: query,
          addEventListener: (_type: string, listener: () => void) => listeners.add(listener),
          removeEventListener: (_type: string, listener: () => void) => listeners.delete(listener),
        }) as unknown as MediaQueryList,
    );
    resizeTo = (small) =>
      act(() => {
        matches = small;
        listeners.forEach((listener) => listener());
      });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('ends the journey on the whole route', () => {
    render(page(null));
    expect(map()).toBe('playing focus:0 reset:0');

    resizeTo(true);
    expect(map()).toBe('static focus:0 reset:1');

    resizeTo(false);
    expect(map()).toBe('static focus:0 reset:1');
  });

  it('leaves the map alone when the journey has already finished', async () => {
    const user = userEvent.setup();
    render(page(null));
    await user.click(screen.getByText('finish'));

    resizeTo(true);

    expect(map()).toBe('static focus:0 reset:0');
  });
});

describe('BirdRecordPage centring', () => {
  const scroll = vi.fn();
  const centred = (behavior: ScrollBehavior) => ({ behavior, block: 'center' });

  beforeEach(() => {
    saveJourneyPreference(true);
    scroll.mockClear();
    HTMLElement.prototype.scrollIntoView = scroll;
  });

  it('centres the map when the record opens', () => {
    render(page(null));

    expect(scroll).toHaveBeenCalledExactlyOnceWith(centred('instant'));
  });

  it('centres the map when switched on', async () => {
    saveJourneyPreference(false);
    const user = userEvent.setup();
    render(page(null));

    await user.click(screen.getByRole('switch'));

    expect(scroll).toHaveBeenCalledExactlyOnceWith(centred('smooth'));
  });

  it('does not scroll when the animation is off', async () => {
    const user = userEvent.setup();
    render(page(null));
    scroll.mockClear();

    await user.click(screen.getByRole('switch'));

    expect(scroll).not.toHaveBeenCalled();
  });

  it('does not scroll after a new sighting', async () => {
    const user = userEvent.setup();
    render(
      <MemoryRouter>
        <BirdRecordPage record={record} newSpotId={2} />
      </MemoryRouter>,
    );

    await user.click(screen.getByRole('switch'));
    await user.click(screen.getByRole('switch'));

    expect(scroll).not.toHaveBeenCalled();
  });
});

describe('BirdRecordPage New badge', () => {
  // `page` selects no new sighting, so the history shows no "New" of its own.
  const renderOn = (now: Date) => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(now);
    saveJourneyPreference(true);
    render(page(null));
  };

  afterEach(() => {
    vi.useRealTimers();
  });

  it('shows the New badge until the end of January 2027', () => {
    renderOn(new Date(2027, 0, 31, 23, 59));

    expect(screen.getByText('New')).toBeInTheDocument();
  });

  it('hides the New badge from 1 February 2027', () => {
    renderOn(new Date(2027, 1, 1, 0, 0));

    expect(screen.queryByText('New')).not.toBeInTheDocument();
  });
});
