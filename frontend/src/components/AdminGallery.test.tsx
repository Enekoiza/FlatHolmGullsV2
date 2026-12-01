import { beforeEach, describe, expect, it, vi } from 'vitest';
import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { AdminGallery } from './AdminGallery';
import * as api from '../services/api';

vi.mock('../services/api');

beforeEach(() => {
  vi.resetAllMocks();
  vi.mocked(api.getAdminPhotoBlobUrl).mockImplementation((path) => Promise.resolve(`blob:${path}`));
});

const emptyPage = (page: number) => ({ photos: [], totalCount: 200, page, pageSize: 100 });

describe('AdminGallery', () => {
  it('shows the skeleton until the first page arrives', async () => {
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(emptyPage(1));

    render(<AdminGallery />);

    expect(screen.getByRole('status')).toHaveTextContent('Loading…');
    expect(screen.getByText('Loading…')).toHaveClass('sr-only');
    expect(await screen.findByText('No photos yet.')).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it('shows the skeleton again while another page is fetched, in both directions', async () => {
    const user = userEvent.setup();
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(emptyPage(1))
      .mockResolvedValueOnce(emptyPage(2))
      .mockReturnValueOnce(new Promise(() => {}));

    render(<AdminGallery />);
    await screen.findByText('No photos yet.');

    await user.click(screen.getByRole('button', { name: 'Next' }));
    await screen.findByText('200 photos — page 2 of 2');
    await user.click(screen.getByRole('button', { name: 'Prev' }));

    expect(screen.getByRole('status')).toHaveTextContent('Loading…');
    expect(screen.getByText('Loading…')).toHaveClass('sr-only');
    expect(api.getAdminGalleryPhotos).toHaveBeenLastCalledWith(1, 100, 'all');
    expect(screen.getByRole('button', { name: 'Prev' })).toBeDisabled();
  });
});

const photo = (overrides: Partial<api.GalleryPhoto> = {}): api.GalleryPhoto => ({
  id: 1,
  photoName: 'one.jpg',
  url: '/admin/photos/1/file',
  thumbnailUrl: '/admin/photos/1/thumb',
  metalRing: 'GJ1',
  displayRing: 'Blue J64',
  spotId: 5,
  sightedDate: null,
  sightedDateDisplay: null,
  submissionDate: null,
  submissionDateDisplay: null,
  isHidden: false,
  reviewedAt: '2026-06-01T00:00:00Z',
  reportCount: 0,
  lastReportedAt: null,
  ...overrides,
});

const pageOf = (photos: api.GalleryPhoto[]) => ({ photos, totalCount: photos.length, page: 1, pageSize: 100 });

describe('AdminGallery moderation', () => {
  it('labels photos that are hidden, reported or not yet reviewed', async () => {
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(
      pageOf([
        photo({ id: 1, isHidden: true }),
        photo({ id: 2, reportCount: 2, lastReportedAt: '2026-06-02T00:00:00Z' }),
        photo({ id: 3, reviewedAt: null }),
      ]),
    );

    render(<AdminGallery />);

    expect(await screen.findByText('Hidden')).toBeInTheDocument();
    expect(screen.getByText('Reported ×2')).toBeInTheDocument();
    expect(screen.getByText('Not reviewed')).toBeInTheDocument();
  });

  it('reloads the first page with the chosen filter', async () => {
    const user = userEvent.setup();
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(pageOf([]));

    render(<AdminGallery />);
    await screen.findByText('No photos yet.');
    await user.click(screen.getByRole('button', { name: 'Hidden only' }));

    expect(api.getAdminGalleryPhotos).toHaveBeenLastCalledWith(1, 100, 'hidden');
    expect(screen.getByRole('button', { name: 'Hidden only' })).toHaveAttribute('aria-pressed', 'true');
  });

  it('hides a photo and then offers to show it again', async () => {
    const user = userEvent.setup();
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([photo()]))
      .mockResolvedValueOnce(
        pageOf([photo({ isHidden: true, reportCount: 3, lastReportedAt: '2026-06-02T00:00:00Z' })]),
      );
    vi.mocked(api.moderateAdminPhoto).mockResolvedValue();

    render(<AdminGallery />);
    await user.click(await screen.findByRole('button', { name: 'Hide' }));

    expect(api.moderateAdminPhoto).toHaveBeenCalledWith(1, 'hide');
    expect(await screen.findByRole('button', { name: 'Show' })).toBeInTheDocument();
    expect(screen.getByText('Hidden')).toBeInTheDocument();
    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(2));
    expect(await screen.findByText('Reported ×3')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Show' })).toBeInTheDocument();
    expect(screen.getByText('Hidden')).toBeInTheDocument();
    expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(2);
  });

  it('only offers Approve for a photo that has not been reviewed, and removes it once approved', async () => {
    const user = userEvent.setup();
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([photo({ id: 1 }), photo({ id: 2, reviewedAt: null })]))
      .mockResolvedValueOnce(
        pageOf([photo({ id: 1 }), photo({ id: 2, reportCount: 1, lastReportedAt: '2026-06-02T00:00:00Z' })]),
      );
    vi.mocked(api.moderateAdminPhoto).mockResolvedValue();

    render(<AdminGallery />);
    const approve = await screen.findByRole('button', { name: 'Approve' });
    expect(screen.getAllByRole('button', { name: 'Approve' })).toHaveLength(1);
    await user.click(approve);

    expect(api.moderateAdminPhoto).toHaveBeenCalledWith(2, 'review');
    expect(screen.queryByRole('button', { name: 'Approve' })).not.toBeInTheDocument();
    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(2));
    expect(await screen.findByText('Reported ×1')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Approve' })).not.toBeInTheDocument();
    expect(screen.queryByText('Not reviewed')).not.toBeInTheDocument();
    expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(2);
  });

  it('removes a photo from the Unreviewed filter once approved and lowers the count', async () => {
    const user = userEvent.setup();
    const p1u = photo({ id: 1, reviewedAt: null });
    const p2u = photo({ id: 2, reviewedAt: null });
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([p1u, p2u]))
      .mockResolvedValueOnce(pageOf([p1u, p2u]))
      .mockResolvedValueOnce(pageOf([p2u]));
    vi.mocked(api.moderateAdminPhoto).mockResolvedValue();

    render(<AdminGallery />);
    await screen.findAllByRole('button', { name: 'Approve' });
    await user.click(screen.getByRole('button', { name: 'Unreviewed' }));
    await user.click((await screen.findAllByRole('button', { name: 'Approve' }))[0]);

    expect(await screen.findAllByRole('listitem')).toHaveLength(1);
    expect(screen.getByText('1 photo — page 1 of 1')).toBeInTheDocument();
    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(3));
    expect(api.getAdminGalleryPhotos).toHaveBeenLastCalledWith(1, 100, 'pending');
  });

  it('removes a photo from the Hidden only filter once shown', async () => {
    const user = userEvent.setup();
    const hidden = photo({ isHidden: true });
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([hidden]))
      .mockResolvedValueOnce(pageOf([hidden]))
      .mockResolvedValueOnce(pageOf([]));
    vi.mocked(api.moderateAdminPhoto).mockResolvedValue();

    render(<AdminGallery />);
    await screen.findByRole('button', { name: 'Show' });
    await user.click(screen.getByRole('button', { name: 'Hidden only' }));
    await user.click(await screen.findByRole('button', { name: 'Show' }));

    expect(await screen.findByText('No photos yet.')).toBeInTheDocument();
    expect(screen.getByText('0 photos — page 1 of 1')).toBeInTheDocument();
    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(3));
    expect(api.getAdminGalleryPhotos).toHaveBeenLastCalledWith(1, 100, 'hidden');
  });

  it('drops a photo from the reported filter once it has been dealt with', async () => {
    const user = userEvent.setup();
    const reported = photo({ reportCount: 2, lastReportedAt: '2026-06-02T00:00:00Z' });
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([reported]))
      .mockResolvedValueOnce(pageOf([reported]))
      .mockResolvedValueOnce(pageOf([]));
    vi.mocked(api.moderateAdminPhoto).mockResolvedValue();

    render(<AdminGallery />);
    await screen.findByRole('button', { name: 'Hide' });
    await user.click(screen.getByRole('button', { name: 'Reported since review' }));
    await user.click(await screen.findByRole('button', { name: 'Hide' }));

    await waitFor(() => expect(api.moderateAdminPhoto).toHaveBeenCalledWith(1, 'hide'));
    expect(await screen.findByText('No photos yet.')).toBeInTheDocument();
    expect(screen.getByText('0 photos — page 1 of 1')).toBeInTheDocument();
    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(3));
    expect(api.getAdminGalleryPhotos).toHaveBeenLastCalledWith(1, 100, 'reported');
  });

  it('applies an action that lands after a filter change to the new list and reloads it', async () => {
    const user = userEvent.setup();
    let resolve!: () => void;
    vi.mocked(api.moderateAdminPhoto).mockReturnValue(
      new Promise<void>((r) => {
        resolve = r;
      }),
    );
    const p1u = photo({ id: 1, reviewedAt: null });
    const p2 = photo({ id: 2, displayRing: 'Red A1' });
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([p1u]))
      .mockResolvedValueOnce(pageOf([p1u]))
      .mockResolvedValueOnce(pageOf([p1u, p2]))
      .mockResolvedValueOnce(pageOf([photo({ id: 1 }), p2]));

    render(<AdminGallery />);
    await screen.findByRole('button', { name: 'Approve' });
    await user.click(screen.getByRole('button', { name: 'Unreviewed' }));
    await user.click(await screen.findByRole('button', { name: 'Approve' }));
    await user.click(screen.getByRole('button', { name: 'All' }));
    await waitFor(() => expect(screen.getAllByRole('listitem')).toHaveLength(2));
    await act(() => Promise.resolve(resolve()));

    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(4));
    expect(await screen.findAllByRole('listitem')).toHaveLength(2);
    expect(screen.getByText('2 photos — page 1 of 1')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Approve' })).not.toBeInTheDocument();
    expect(api.getAdminGalleryPhotos).toHaveBeenLastCalledWith(1, 100, 'all');
  });

  it('refills the current page from the server after a photo leaves the filter', async () => {
    const user = userEvent.setup();
    const p1u = photo({ id: 1, reviewedAt: null });
    const p2u = photo({ id: 2, reviewedAt: null });
    const p3u = photo({ id: 3, reviewedAt: null, displayRing: 'Red A3' });
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([p1u, p2u]))
      .mockResolvedValueOnce({ photos: [p1u, p2u], totalCount: 102, page: 1, pageSize: 100 })
      .mockResolvedValueOnce({ photos: [p2u, p3u], totalCount: 101, page: 1, pageSize: 100 });
    vi.mocked(api.moderateAdminPhoto).mockResolvedValue();

    render(<AdminGallery />);
    await screen.findAllByRole('button', { name: 'Approve' });
    await user.click(screen.getByRole('button', { name: 'Unreviewed' }));
    await user.click((await screen.findAllByRole('button', { name: 'Approve' }))[0]);

    expect(await screen.findByText('Red A3')).toBeInTheDocument();
    expect(screen.getByText('101 photos — page 1 of 2')).toBeInTheDocument();
  });

  it('steps back to the last page when the current one empties', async () => {
    const user = userEvent.setup();
    const pa = photo({ id: 10 });
    const pb = photo({ id: 11 });
    let resolveEmpty!: (r: api.GalleryPhotosResponse) => void;
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce({ photos: [pa], totalCount: 101, page: 1, pageSize: 100 })
      .mockResolvedValueOnce({ photos: [pb], totalCount: 101, page: 2, pageSize: 100 })
      .mockReturnValueOnce(
        new Promise<api.GalleryPhotosResponse>((r) => {
          resolveEmpty = r;
        }),
      )
      .mockResolvedValueOnce({ photos: [pa], totalCount: 100, page: 1, pageSize: 100 });
    vi.mocked(api.deleteAdminPhoto).mockResolvedValue();
    vi.spyOn(window, 'confirm').mockReturnValue(true);

    render(<AdminGallery />);
    await screen.findByRole('button', { name: 'Delete' });
    await user.click(screen.getByRole('button', { name: 'Next' }));
    await screen.findByText('101 photos — page 2 of 2');
    await user.click(screen.getByRole('button', { name: 'Delete' }));

    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(3));
    expect(screen.getByRole('status')).toBeInTheDocument();
    expect(screen.queryByText('No photos yet.')).not.toBeInTheDocument();
    expect(screen.queryByText(/page 2 of 1/)).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Prev' })).toBeDisabled();

    await act(() => Promise.resolve(resolveEmpty({ photos: [], totalCount: 100, page: 2, pageSize: 100 })));

    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(4));
    expect(await screen.findByText('100 photos — page 1 of 1')).toBeInTheDocument();
    expect(api.getAdminGalleryPhotos).toHaveBeenLastCalledWith(1, 100, 'all');
    expect(screen.queryByText('No photos yet.')).not.toBeInTheDocument();
    expect(screen.queryByText(/page 2 of 1/)).not.toBeInTheDocument();
  });

  it('reloads after every action so an older refresh cannot undo a newer one', async () => {
    const user = userEvent.setup();
    const a = photo({ id: 1 });
    const b = photo({ id: 2, displayRing: 'Red A1' });
    let resolveStale!: (r: api.GalleryPhotosResponse) => void;
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([a, b]))
      .mockReturnValueOnce(
        new Promise<api.GalleryPhotosResponse>((r) => {
          resolveStale = r;
        }),
      )
      .mockResolvedValueOnce(pageOf([photo({ id: 2, displayRing: 'Red A1', isHidden: true })]));
    vi.mocked(api.deleteAdminPhoto).mockResolvedValue();
    vi.mocked(api.moderateAdminPhoto).mockResolvedValue();
    vi.spyOn(window, 'confirm').mockReturnValue(true);

    render(<AdminGallery />);
    await user.click((await screen.findAllByRole('button', { name: 'Delete' }))[0]);
    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(2));
    await user.click(await screen.findByRole('button', { name: 'Hide' }));
    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(3));
    await act(() => Promise.resolve(resolveStale(pageOf([b]))));

    expect(await screen.findByRole('button', { name: 'Show' })).toBeInTheDocument();
    expect(screen.getByText('Hidden')).toBeInTheDocument();
  });

  it('keeps the photos on screen when the refresh after an action fails', async () => {
    const user = userEvent.setup();
    const a = photo({ id: 1 });
    const b = photo({ id: 2, displayRing: 'Red A1' });
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([a, b]))
      .mockRejectedValueOnce(new Error('Network down.'));
    vi.mocked(api.deleteAdminPhoto).mockResolvedValue();
    vi.spyOn(window, 'confirm').mockReturnValue(true);

    render(<AdminGallery />);
    await user.click((await screen.findAllByRole('button', { name: 'Delete' }))[0]);

    expect(await screen.findByRole('alert')).toHaveTextContent('Network down.');
    expect(screen.getAllByRole('listitem')).toHaveLength(1);
    expect(screen.getByText('Red A1')).toBeInTheDocument();
    expect(screen.getByText('1 photo — page 1 of 1')).toBeInTheDocument();
  });

  it('still replaces the list with the error when another page fails to load', async () => {
    const user = userEvent.setup();
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce({ photos: [photo({ id: 10 })], totalCount: 101, page: 1, pageSize: 100 })
      .mockRejectedValueOnce(new Error('Could not load page.'));

    render(<AdminGallery />);
    await screen.findByRole('button', { name: 'Delete' });
    await user.click(screen.getByRole('button', { name: 'Next' }));

    expect(await screen.findByText('Could not load page.')).toBeInTheDocument();
    expect(screen.queryAllByRole('listitem')).toHaveLength(0);
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Prev' })).toBeEnabled();
  });

  it('judges an action that lands after a filter change against the filter now shown', async () => {
    const user = userEvent.setup();
    let resolve!: () => void;
    vi.mocked(api.moderateAdminPhoto).mockReturnValue(
      new Promise<void>((r) => {
        resolve = r;
      }),
    );
    const p1u = photo({ id: 1, reviewedAt: null });
    const p2u = photo({ id: 2, reviewedAt: null, displayRing: 'Red A1' });
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([p1u]))
      .mockResolvedValueOnce(pageOf([p1u, p2u]))
      .mockReturnValueOnce(new Promise(() => {}));

    render(<AdminGallery />);
    await user.click(await screen.findByRole('button', { name: 'Hide' }));
    await user.click(screen.getByRole('button', { name: 'Unreviewed' }));
    await waitFor(() => expect(screen.getAllByRole('listitem')).toHaveLength(2));
    await act(() => Promise.resolve(resolve()));

    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(3));
    expect(screen.getAllByRole('listitem')).toHaveLength(1);
    expect(screen.queryByText('Blue J64')).not.toBeInTheDocument();
    expect(screen.getByText('1 photo — page 1 of 1')).toBeInTheDocument();
  });

  it('drops a photo from the reported filter on any action, whatever its report times say', async () => {
    const user = userEvent.setup();
    const reported = photo({
      reportCount: 1,
      reviewedAt: '2026-06-01T00:00:00',
      lastReportedAt: '2999-01-01T00:00:00',
    });
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([reported]))
      .mockResolvedValueOnce(pageOf([reported]))
      .mockReturnValueOnce(new Promise(() => {}));
    vi.mocked(api.moderateAdminPhoto).mockResolvedValue();

    render(<AdminGallery />);
    await screen.findByRole('button', { name: 'Hide' });
    await user.click(screen.getByRole('button', { name: 'Reported since review' }));
    await user.click(await screen.findByRole('button', { name: 'Hide' }));

    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(3));
    expect(screen.getByText('No photos yet.')).toBeInTheDocument();
    expect(screen.getByText('0 photos — page 1 of 1')).toBeInTheDocument();
  });

  it('deletes a photo only after confirmation', async () => {
    const user = userEvent.setup();
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([photo()]))
      .mockResolvedValueOnce(pageOf([]));
    vi.mocked(api.deleteAdminPhoto).mockResolvedValue();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);

    render(<AdminGallery />);
    const del = await screen.findByRole('button', { name: 'Delete' });

    await user.click(del);
    expect(api.deleteAdminPhoto).not.toHaveBeenCalled();

    await user.click(del);
    expect(confirm).toHaveBeenCalledTimes(2);
    expect(api.deleteAdminPhoto).toHaveBeenCalledWith(1);
    expect(await screen.findByText('No photos yet.')).toBeInTheDocument();
    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(2));
    expect(api.getAdminGalleryPhotos).toHaveBeenLastCalledWith(1, 100, 'all');
  });

  it('keeps each photo locked until its own action finishes', async () => {
    const user = userEvent.setup();
    const a = photo({ id: 1 });
    const b = photo({ id: 2, displayRing: 'Red A1' });
    const resolvers = new Map<number, () => void>();
    vi.mocked(api.deleteAdminPhoto).mockImplementation(
      (id) =>
        new Promise<void>((r) => {
          resolvers.set(id, r);
        }),
    );
    vi.mocked(api.getAdminGalleryPhotos)
      .mockResolvedValueOnce(pageOf([a, b]))
      .mockResolvedValueOnce(pageOf([b]))
      .mockReturnValueOnce(new Promise(() => {}));
    vi.spyOn(window, 'confirm').mockReturnValue(true);

    render(<AdminGallery />);
    const [deleteA, deleteB] = await screen.findAllByRole('button', { name: 'Delete' });
    await user.click(deleteA);
    await user.click(deleteB);

    expect(deleteA).toBeDisabled();
    expect(deleteB).toBeDisabled();

    await act(() => Promise.resolve(resolvers.get(1)?.()));
    await waitFor(() => expect(api.getAdminGalleryPhotos).toHaveBeenCalledTimes(2));

    expect(screen.getAllByRole('listitem')).toHaveLength(1);
    expect(screen.getByRole('button', { name: 'Delete' })).toBeDisabled();
    expect(api.deleteAdminPhoto).toHaveBeenCalledTimes(2);
    expect(api.deleteAdminPhoto).toHaveBeenNthCalledWith(1, 1);
    expect(api.deleteAdminPhoto).toHaveBeenNthCalledWith(2, 2);

    await act(() => Promise.resolve(resolvers.get(2)?.()));

    expect(await screen.findByText('No photos yet.')).toBeInTheDocument();
    expect(api.deleteAdminPhoto).toHaveBeenCalledTimes(2);
  });

  it('shows the error when an action fails and leaves the photo as it was', async () => {
    const user = userEvent.setup();
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(pageOf([photo()]));
    vi.mocked(api.moderateAdminPhoto).mockRejectedValue(new Error('Server said no.'));

    render(<AdminGallery />);
    await user.click(await screen.findByRole('button', { name: 'Hide' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Server said no.');
    const card = screen.getByRole('button', { name: 'Hide' }).closest('li') as HTMLElement;
    expect(within(card).queryByText('Hidden')).not.toBeInTheDocument();
  });

  it('loads a thumbnail through the authenticated admin route', async () => {
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(pageOf([photo()]));

    render(<AdminGallery />);

    const image = await screen.findByRole('img', { name: 'Blue J64' });
    expect(image).toHaveAttribute('src', 'blob:/admin/photos/1/thumb');
    expect(api.getAdminPhotoBlobUrl).toHaveBeenCalledWith('/admin/photos/1/thumb', expect.any(AbortSignal));
  });

  it('aborts the thumbnail request when the photo leaves the page', async () => {
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(pageOf([photo()]));
    vi.mocked(api.getAdminPhotoBlobUrl).mockReturnValue(new Promise(() => {}));

    const { unmount } = render(<AdminGallery />);
    await waitFor(() => expect(api.getAdminPhotoBlobUrl).toHaveBeenCalled());
    const signal = vi.mocked(api.getAdminPhotoBlobUrl).mock.calls[0][1] as AbortSignal;
    expect(signal.aborted).toBe(false);

    unmount();

    expect(signal.aborted).toBe(true);
  });

  it('opens the full photo through the authenticated admin route', async () => {
    const user = userEvent.setup();
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(pageOf([photo()]));

    render(<AdminGallery />);
    await user.click(await screen.findByRole('button', { name: 'View photo of Blue J64' }));

    const image = await screen.findByRole('img', { name: 'Sighting' });
    expect(image).toHaveAttribute('src', 'blob:/admin/photos/1/file');
  });

  it('shows the thumbnail of a hidden photo under the Hidden only filter', async () => {
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(pageOf([photo({ isHidden: true })]));

    render(<AdminGallery />);

    expect(await screen.findByRole('img', { name: 'Blue J64' })).toHaveAttribute(
      'src',
      'blob:/admin/photos/1/thumb',
    );
  });

  it('releases the object URL when the photo is removed from the page', async () => {
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(pageOf([photo()]));

    const { unmount } = render(<AdminGallery />);
    await screen.findByRole('img', { name: 'Blue J64' });
    unmount();

    expect(api.releasePhotoBlobUrl).toHaveBeenCalledWith('blob:/admin/photos/1/thumb');
  });

  it('says so when a photo cannot be loaded', async () => {
    vi.mocked(api.getAdminGalleryPhotos).mockResolvedValue(pageOf([photo()]));
    vi.mocked(api.getAdminPhotoBlobUrl).mockRejectedValue({ status: 404 });

    render(<AdminGallery />);

    expect(await screen.findByText('Image unavailable')).toBeInTheDocument();
  });
});
