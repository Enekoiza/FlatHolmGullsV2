import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import { AdminPhotoImage } from './AdminPhotoImage';
import * as api from '../services/api';

vi.mock('../services/api');

beforeEach(() => {
  vi.resetAllMocks();
});

describe('AdminPhotoImage', () => {
  it('aborts the request for the previous path when the path changes, without showing an error', async () => {
    vi.mocked(api.getAdminPhotoBlobUrl).mockImplementation(
      (_path, signal) =>
        new Promise((_, reject) => {
          signal?.addEventListener('abort', () => reject(new DOMException('Aborted', 'AbortError')));
        }),
    );

    const { rerender } = render(<AdminPhotoImage path="/a" alt="x" />);
    rerender(<AdminPhotoImage path="/b" alt="x" />);

    await waitFor(() => expect(api.getAdminPhotoBlobUrl).toHaveBeenCalledTimes(2));
    await waitFor(() => expect(vi.mocked(api.getAdminPhotoBlobUrl).mock.calls[0][1]?.aborted).toBe(true));

    expect(screen.queryByText('Image unavailable')).not.toBeInTheDocument();
  });

  it('drops the previous image while the next path loads', async () => {
    vi.mocked(api.getAdminPhotoBlobUrl).mockImplementation((path) =>
      path === '/a' ? Promise.resolve('blob:/a') : new Promise(() => {}),
    );

    const { rerender } = render(<AdminPhotoImage path="/a" alt="x" />);
    expect(await screen.findByRole('img')).toHaveAttribute('src', 'blob:/a');
    rerender(<AdminPhotoImage path="/b" alt="x" />);

    expect(screen.queryByRole('img')).toBeNull();
    expect(api.releasePhotoBlobUrl).toHaveBeenCalledWith('blob:/a');
  });

  it('clears a previous failure when the path changes', async () => {
    vi.mocked(api.getAdminPhotoBlobUrl).mockImplementation((path) =>
      path === '/a' ? Promise.reject(new Error('x')) : Promise.resolve('blob:/b'),
    );

    const { rerender } = render(<AdminPhotoImage path="/a" alt="x" />);
    expect(await screen.findByText('Image unavailable')).toBeInTheDocument();
    rerender(<AdminPhotoImage path="/b" alt="x" />);

    expect(await screen.findByRole('img')).toHaveAttribute('src', 'blob:/b');
    expect(screen.queryByText('Image unavailable')).not.toBeInTheDocument();
  });
});
