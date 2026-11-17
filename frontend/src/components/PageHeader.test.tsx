import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { PageHeader } from './PageHeader';

describe('PageHeader', () => {
  it('renders the eyebrow, title, description and actions', () => {
    render(
      <PageHeader
        eyebrow="News"
        title="Latest news"
        description="Updates from the group."
        actions={<button type="button">New post</button>}
      />,
    );

    expect(screen.getByRole('heading', { level: 1, name: 'Latest news' })).toBeInTheDocument();
    expect(screen.getByText('News')).toBeInTheDocument();
    expect(screen.getByText('Updates from the group.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'New post' })).toBeInTheDocument();
  });

  it('omits the optional parts when they are not given', () => {
    render(<PageHeader title="Gallery" size="admin" />);

    expect(screen.getByRole('heading', { level: 1, name: 'Gallery' })).toBeInTheDocument();
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
  });

  it('does not create a banner landmark', () => {
    render(<PageHeader title="Gallery" size="admin" />);

    expect(screen.queryByRole('banner')).not.toBeInTheDocument();
  });
});
