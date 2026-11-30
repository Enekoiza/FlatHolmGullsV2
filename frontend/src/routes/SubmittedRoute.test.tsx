import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { SubmittedRoute } from './SubmittedRoute';

vi.mock('../maps', () => ({ PinPreviewMap: () => null }));

describe('SubmittedRoute', () => {
  // Nothing has been submitted in this session, which is what a reload looks like.
  it('explains that there is nothing to show after a reload', () => {
    render(
      <MemoryRouter initialEntries={['/submitted']}>
        <SubmittedRoute />
      </MemoryRouter>,
    );

    expect(screen.getByText(/There is nothing to show here/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Record a sighting' })).toHaveAttribute('href', '/');
  });
});
