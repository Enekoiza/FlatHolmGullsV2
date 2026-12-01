import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { AdminGallery } from './AdminGallery';
import * as api from '../services/api';

vi.mock('../services/api');

beforeEach(() => {
  vi.resetAllMocks();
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
    expect(api.getAdminGalleryPhotos).toHaveBeenLastCalledWith(1, 100);
    expect(screen.getByRole('button', { name: 'Prev' })).toBeDisabled();
  });
});
