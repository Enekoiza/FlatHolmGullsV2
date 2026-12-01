import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { StatisticsPage } from './StatisticsPage';
import * as api from '../services/api';

vi.mock('../services/api');
vi.mock('../components/PageMeta', () => ({ PageMeta: () => null }));

describe('StatisticsPage', () => {
  it('shows a skeleton until statistics fail to load', async () => {
    vi.mocked(api.getStatistics).mockRejectedValue(new Error('Statistics failed.'));

    render(
      <MemoryRouter>
        <StatisticsPage />
      </MemoryRouter>,
    );

    expect(screen.getByRole('status')).toHaveTextContent('Loading statistics…');
    expect(await screen.findByText('Statistics failed.')).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it('shows a skeleton until statistics arrive', async () => {
    vi.mocked(api.getStatistics).mockResolvedValue({
      sightingsByYear: [],
      visitorCountries: [],
      oldestLivingBirds: [],
    });

    render(
      <MemoryRouter>
        <StatisticsPage />
      </MemoryRouter>,
    );

    expect(screen.getByRole('status')).toHaveTextContent('Loading statistics…');
    expect(await screen.findByRole('heading', { name: 'Sightings by year' })).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
    expect(screen.getByText('No sightings recorded yet.')).toBeInTheDocument();
    expect(screen.getByText('No submissions recorded yet.')).toBeInTheDocument();
    expect(screen.getByText('No living, ringed birds on record yet.')).toBeInTheDocument();
  });
});
