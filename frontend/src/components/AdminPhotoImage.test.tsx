import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import { AdminPhotoImage } from './AdminPhotoImage';
import * as api from '../services/api';

vi.mock('../services/api');

beforeEach(() => {
  vi.resetAllMocks();
});

describe('AdminPhotoImage', () => {
  it('does not show the image as unavailable when its request is aborted', async () => {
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
});
