import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { AboutPage } from './AboutPage';

vi.mock('../components/SightingsMap', () => ({ SightingsMap: () => null }));

describe('AboutPage', () => {
  it('links to the sighting form on this site', () => {
    render(
      <MemoryRouter>
        <AboutPage />
      </MemoryRouter>,
    );

    const link = screen.getByRole('link', { name: 'Flat Holm Gulls Project Webpage' });
    expect(link).toHaveAttribute('href', '/');
    expect(link).not.toHaveAttribute('target');
  });
});
