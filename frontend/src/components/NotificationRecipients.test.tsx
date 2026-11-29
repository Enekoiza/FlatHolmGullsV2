import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { NotificationRecipients } from './NotificationRecipients';
import * as api from '../services/api';

vi.mock('../services/api');

beforeEach(() => {
  vi.resetAllMocks();
});

describe('NotificationRecipients', () => {
  it('shows the loading message until the list arrives', async () => {
    vi.mocked(api.getAdminNotificationRecipients).mockResolvedValue([
      { id: 1, email: 'ann@example.com', isActive: true, createdDisplay: '01/01/2026' },
    ]);

    render(<NotificationRecipients />);

    expect(screen.getByText('Loading…')).toBeInTheDocument();
    expect(await screen.findByText('ann@example.com')).toBeInTheDocument();
    expect(screen.queryByText('Loading…')).not.toBeInTheDocument();
  });

  it('replaces the loading message with the error', async () => {
    vi.mocked(api.getAdminNotificationRecipients).mockRejectedValue(new Error('Recipients failed.'));

    render(<NotificationRecipients />);

    expect(await screen.findByText('Recipients failed.')).toBeInTheDocument();
    expect(screen.queryByText('Loading…')).not.toBeInTheDocument();
  });
});
