import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { SupportPage } from './SupportPage';

function renderPage() {
  render(
    <MemoryRouter>
      <SupportPage />
    </MemoryRouter>,
  );
}

describe('SupportPage', () => {
  it('names the support contact with a mailto link', () => {
    renderPage();

    expect(screen.getByRole('heading', { level: 1, name: 'Support' })).toBeInTheDocument();
    expect(screen.getByText(/Aurora Gonzalo Tarodo/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'flatholmgulls@gmail.com' })).toHaveAttribute(
      'href',
      'mailto:flatholmgulls@gmail.com',
    );
  });

  it('explains how to get help with sightings, emails and uploads', () => {
    renderPage();

    expect(screen.getByRole('heading', { name: 'Correct or delete a sighting' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Stop email updates' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'A sighting in the app has not uploaded' })).toBeInTheDocument();
    expect(screen.getByText(/Needs attention/)).toBeInTheDocument();
  });

  it('links to the privacy notice', () => {
    renderPage();

    expect(screen.getByRole('link', { name: 'privacy notice' })).toHaveAttribute('href', '/privacy');
  });
});
