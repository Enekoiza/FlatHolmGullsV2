import { beforeEach, describe, expect, it, onTestFinished, vi } from 'vitest';
import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { flushSync } from 'react-dom';
import { NotificationBell } from './NotificationBell';
import * as api from '../services/api';
import type { Notification } from '../services/api';

vi.mock('../services/api');

function note(id: number): Notification {
  return {
    id,
    type: 'BirdReportedDead',
    message: `Note ${id}`,
    ring: null,
    metalRing: null,
    spotId: null,
    createdDisplay: 'now',
  };
}

beforeEach(() => {
  vi.resetAllMocks();
  vi.mocked(api.getNotifications).mockResolvedValue({ total: 2, notifications: [note(2), note(1)] });
  vi.mocked(api.markNotificationsRead).mockResolvedValue(undefined);
});

// A browser runs pending microtasks between listeners of a user-initiated event, so React has
// committed before document sees the click.
function commitBeforeDocument() {
  const commit = () => flushSync(() => {});
  document.body.addEventListener('click', commit);
  onTestFinished(() => document.body.removeEventListener('click', commit));
}

async function pressFromKeyboard(el: HTMLElement) {
  await act(async () => {
    el.dispatchEvent(new MouseEvent('click', { bubbles: true, detail: 0 }));
    await Promise.resolve();
  });
}

async function openPanel() {
  render(<NotificationBell />);
  await userEvent.click(await screen.findByRole('button', { name: 'Notifications (2 unread)' }));
  expect(await screen.findByText('Note 2')).toBeInTheDocument();
}

describe('NotificationBell', () => {
  it('keeps the panel open after marking one notification read from the keyboard', async () => {
    await openPanel();
    commitBeforeDocument();

    await pressFromKeyboard(screen.getAllByRole('button', { name: 'Mark as read' })[0]);

    expect(screen.queryByText('Note 2')).not.toBeInTheDocument();
    expect(screen.getByText('Note 1')).toBeInTheDocument();
    expect(api.markNotificationsRead).toHaveBeenCalledWith([2]);
  });

  it('keeps the panel open when marking all read fails after a keyboard press', async () => {
    vi.mocked(api.markNotificationsRead).mockRejectedValue(new Error('offline'));
    await openPanel();
    commitBeforeDocument();

    await pressFromKeyboard(screen.getByRole('button', { name: 'Mark all as read' }));

    expect(screen.getByText('Note 2')).toBeInTheDocument();
    expect(screen.getByText('Note 1')).toBeInTheDocument();
  });
});
