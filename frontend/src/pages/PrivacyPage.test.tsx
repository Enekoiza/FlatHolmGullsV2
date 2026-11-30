import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { PrivacyPage } from './PrivacyPage';

describe('PrivacyPage', () => {
  it('renders the notice with a way to contact the group', () => {
    render(<PrivacyPage />);

    expect(screen.getByRole('heading', { level: 1, name: 'Privacy notice' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Who receives your data' })).toBeInTheDocument();
    const links = screen.getAllByRole('link', { name: 'flatholmgulls@gmail.com' });
    expect(links.length).toBeGreaterThan(0);
    expect(links[0]).toHaveAttribute('href', 'mailto:flatholmgulls@gmail.com');
  });

  it('discloses the unencrypted lookup and the per-visit submission flags', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/unencrypted connection/i)).toBeInTheDocument();
    expect(screen.getByText(/submitted a sighting, a photo or an email address/i)).toBeInTheDocument();
  });

  it('mentions that the batch guide is remembered', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/whether you have seen the guide to recording several gulls/i)).toBeInTheDocument();
  });

  it('warns that original photos keep their location data', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/original file can be opened by anyone/i)).toBeInTheDocument();
  });
});
