import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { SubmittedPage } from './SubmittedPage';
import { downloadBirdDocuments } from '../services/api';
import type { SubmittedBatch } from '../services/submitted-batch';

vi.mock('../maps', () => ({
  PinPreviewMap: ({ lat, lon }: { lat: number; lon: number }) => <div data-testid="pin-preview">{`${lat} ${lon}`}</div>,
}));

const photo = (id: number) => ({ id, file: new File(['x'], `${id}.jpg`, { type: 'image/jpeg' }) });

const BATCH: SubmittedBatch = {
  date: '2026-10-01',
  lat: 36.7509,
  lon: -4.0527,
  observer: 'Ann',
  email: 'ann@example.com',
  notifyOnFutureSightings: true,
  birds: [
    {
      id: 1,
      ring: 'J64',
      colour: 'Blue',
      species: 'Lesser Black-backed Gull',
      status: 'Alive',
      notes: '',
      photos: [],
      photoError: '',
      saved: { publicId: 'bird-one', spotId: 7 },
    },
    {
      id: 2,
      ring: 'J65',
      colour: 'Orange',
      species: 'Herring Gull',
      status: 'Dead',
      notes: 'Found on the beach',
      photos: [photo(1), photo(2)],
      photoError: '',
      saved: { publicId: 'bird-two', spotId: 8 },
    },
  ],
};

vi.mock('../services/api', () => ({ downloadBirdDocuments: vi.fn() }));

function Probe() {
  const location = useLocation();
  return <pre data-testid="location">{JSON.stringify([location.pathname, location.state])}</pre>;
}

function renderPage(onRecordMore = vi.fn()) {
  return render(
    <MemoryRouter initialEntries={['/submitted']}>
      <Routes>
        <Route path="/submitted" element={<SubmittedPage batch={BATCH} onRecordMore={onRecordMore} />} />
        <Route path="/bird/:ring" element={<Probe />} />
      </Routes>
    </MemoryRouter>,
  );
}

const gull = (n: number) => within(screen.getByRole('listitem', { name: `Gull ${n}` }));

describe('SubmittedPage', () => {
  // jsdom implements neither method, and the photo thumbnails use both.
  beforeEach(() => {
    Object.assign(URL, { createObjectURL: () => 'blob:photo', revokeObjectURL: () => {} });
  });
  afterEach(() => {
    vi.mocked(downloadBirdDocuments).mockReset();
    Reflect.deleteProperty(URL, 'createObjectURL');
    Reflect.deleteProperty(URL, 'revokeObjectURL');
  });

  it('shows the shared details', () => {
    renderPage();

    expect(screen.getByRole('heading', { level: 1, name: 'Your sightings are saved' })).toBeInTheDocument();
    expect(screen.getByText('2 gulls were recorded.')).toBeInTheDocument();
    expect(screen.getByText('1 October 2026')).toBeInTheDocument();
    expect(screen.getByText('36.7509, -4.0527')).toBeInTheDocument();
    expect(screen.getByTestId('pin-preview')).toHaveTextContent('36.7509 -4.0527');
    expect(screen.getByText('Ann')).toBeInTheDocument();
    expect(screen.getByText('ann@example.com')).toBeInTheDocument();
    expect(screen.getByText('Yes, for these gulls')).toBeInTheDocument();
  });

  it('shows every gull with its details and photos', () => {
    renderPage();

    expect(gull(1).getByText('Blue J64')).toBeInTheDocument();
    expect(gull(1).getByText('Lesser Black-backed Gull')).toBeInTheDocument();
    expect(gull(1).getByText('Alive')).toBeInTheDocument();
    expect(gull(1).getByText('No photos')).toBeInTheDocument();
    expect(gull(2).getByText('Orange J65')).toBeInTheDocument();
    expect(gull(2).getByText('Herring Gull')).toBeInTheDocument();
    expect(gull(2).getByText('Dead')).toBeInTheDocument();
    expect(gull(2).getByText('Found on the beach')).toBeInTheDocument();
    expect(gull(2).getAllByRole('img')).toHaveLength(2);
  });

  it('links each gull to its record with the new sighting highlighted', async () => {
    renderPage();
    expect(gull(1).getByRole('link', { name: /View record for Blue J64/ })).toHaveAttribute('href', '/bird/bird-one');

    await userEvent.click(gull(2).getByRole('link', { name: /View record for Orange J65/ }));

    expect(JSON.parse(screen.getByTestId('location').textContent ?? '')).toEqual(['/bird/bird-two', { newSpotId: 8 }]);
  });

  const pdfButton = () => screen.getByRole('button', { name: 'Download as PDF' });
  const excelButton = () => screen.getByRole('button', { name: 'Download as Excel' });

  it('downloads every submitted gull as PDF or Excel', async () => {
    vi.mocked(downloadBirdDocuments).mockResolvedValue(undefined);
    renderPage();

    await userEvent.click(pdfButton());
    await userEvent.click(excelButton());

    expect(vi.mocked(downloadBirdDocuments).mock.calls).toEqual([
      [['bird-one', 'bird-two'], 'pdf'],
      [['bird-one', 'bird-two'], 'xlsx'],
    ]);
  });

  it('disables both buttons while a file is being prepared', async () => {
    let finish = () => {};
    vi.mocked(downloadBirdDocuments).mockReturnValue(new Promise<void>((resolve) => (finish = resolve)));
    renderPage();

    await userEvent.click(pdfButton());

    expect(screen.getByRole('button', { name: 'Preparing…' })).toBeDisabled();
    expect(excelButton()).toBeDisabled();

    await act(() => {
      finish();
      return Promise.resolve();
    });
    expect(pdfButton()).toBeEnabled();
    expect(excelButton()).toBeEnabled();
  });

  it('explains why a download failed', async () => {
    const message = 'Too many downloads. Please wait a minute and try again.';
    vi.mocked(downloadBirdDocuments).mockRejectedValue(new Error(message));
    renderPage();

    await userEvent.click(excelButton());

    expect(screen.getByRole('alert')).toHaveTextContent(message);
    expect(excelButton()).toBeEnabled();
  });

  it('offers to record more sightings', async () => {
    const onRecordMore = vi.fn();
    renderPage(onRecordMore);

    await userEvent.click(screen.getByRole('button', { name: 'Record more sightings' }));

    expect(onRecordMore).toHaveBeenCalledTimes(1);
  });
});
