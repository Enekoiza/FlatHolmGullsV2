import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { Skeleton, type SkeletonVariant } from './Skeleton';

const VARIANTS: SkeletonVariant[] = ['page', 'cards', 'list', 'table', 'gallery'];

describe('Skeleton', () => {
  it('announces the loading label as a status', () => {
    render(<Skeleton variant="page" label="Loading bird record…" />);

    expect(screen.getByRole('status')).toHaveTextContent('Loading bird record…');
    expect(screen.getByText('Loading bird record…')).toHaveClass('sr-only');
  });

  it('defaults the label to Loading…', () => {
    render(<Skeleton variant="table" />);

    expect(screen.getByRole('status')).toHaveTextContent('Loading…');
  });

  it('hides the placeholder blocks from assistive technology', () => {
    render(<Skeleton variant="cards" />);

    const blocks = screen.getByRole('status').querySelector('[aria-hidden="true"]');
    expect(blocks).not.toBeNull();
    expect(blocks).toHaveTextContent('');
    expect(blocks!.children.length).toBeGreaterThan(0);
  });

  it('renders a distinct shape for each variant', () => {
    const shapes = VARIANTS.map((variant) => {
      const { container, unmount } = render(<Skeleton variant={variant} />);
      const html = container.innerHTML;
      unmount();
      return html;
    });

    expect(new Set(shapes).size).toBe(VARIANTS.length);
  });

  it.each(VARIANTS)('stops animating the %s variant when reduced motion is requested', (variant) => {
    render(<Skeleton variant={variant} />);

    const blocks = screen.getByRole('status').querySelector('[aria-hidden="true"]');
    expect(blocks).toHaveClass('animate-pulse', 'motion-reduce:animate-none');
  });
});
