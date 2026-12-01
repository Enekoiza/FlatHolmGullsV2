import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { UnsubscribePage } from './UnsubscribePage';

vi.mock('../services/api', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../services/api')>()),
  getMySubscriptions: vi.fn().mockResolvedValue({
    email: 'a@example.com',
    subscriptions: [{ id: 1, ring: 'J64', isActive: true }],
  }),
}));

describe('UnsubscribePage', () => {
  it('shows a skeleton while preferences load', async () => {
    render(
      <MemoryRouter>
        <UnsubscribePage token="test-token" />
      </MemoryRouter>,
    );
    expect(screen.getByRole('status')).toHaveTextContent('Loading your preferences…');
    expect(screen.getByRole('status')).toHaveClass('mx-auto', 'max-w-[640px]');
    await screen.findByRole('switch', { name: 'Email updates for J64' });
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it('names each subscription switch after its bird', async () => {
    render(
      <MemoryRouter>
        <UnsubscribePage token="test-token" />
      </MemoryRouter>,
    );
    expect(await screen.findByRole('switch', { name: 'Email updates for J64' })).toBeInTheDocument();
  });
});
