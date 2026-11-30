import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { Header } from './Header';

function renderHomeLink() {
  render(
    <MemoryRouter>
      <Header signedIn={false} onLogout={vi.fn()} />
    </MemoryRouter>,
  );

  return screen.getByRole('link', { name: /Flat Holm Gulls/ });
}

describe('Header', () => {
  it('shows the seagull logo inside the home link', () => {
    const homeLink = renderHomeLink();

    expect(homeLink).toHaveAttribute('href', '/');
    expect(homeLink).toHaveTextContent('Flat Holm Gulls');
    expect(homeLink.querySelector('img')).toHaveAttribute('src', '/apple-touch-icon.png');
  });

  it('renders the logo as a decorative image with fixed dimensions', () => {
    const logo = renderHomeLink().querySelector('img');

    expect(logo).toHaveAttribute('alt', '');
    expect(logo).toHaveAttribute('width', '40');
    expect(logo).toHaveAttribute('height', '40');
  });
});
