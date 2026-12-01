import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { NewsPage } from './NewsPage';
import * as api from '../services/api';

vi.mock('../services/api');
vi.mock('../components/PageMeta', () => ({ PageMeta: () => null }));

describe('NewsPage', () => {
  it('shows a skeleton until news arrives', async () => {
    vi.mocked(api.getNews).mockResolvedValue([]);

    render(<NewsPage signedIn={false} />);

    expect(screen.getByRole('status')).toHaveTextContent('Loading news…');
    expect(await screen.findByText('No news yet.')).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });
});
