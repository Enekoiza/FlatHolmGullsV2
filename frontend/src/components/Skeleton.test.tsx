import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { Skeleton, SkeletonLine, type SkeletonVariant } from './Skeleton';

const VARIANTS: SkeletonVariant[] = ['page', 'cards', 'stats', 'list', 'table', 'gallery', 'sightings'];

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

  it('draws the statistics layout: two chart cards and a full-width third', () => {
    render(<Skeleton variant="cards" />);

    const grid = screen.getByRole('status').querySelector('[aria-hidden="true"]')!;
    expect(grid.children.length).toBe(3);
    expect(grid.children[2]).toHaveClass('lg:col-span-2');
    expect(grid.children[0]).not.toHaveClass('lg:col-span-2');
    expect(grid.children[1]).not.toHaveClass('lg:col-span-2');
    for (const child of Array.from(grid.children)) {
      expect(child.lastElementChild).toHaveClass('h-[280px]');
    }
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

describe('SkeletonLine', () => {
  it('renders a decorative pulsing bar with the given size and no status', () => {
    const { container } = render(<SkeletonLine className="h-3.5 w-40" />);

    expect(screen.queryByRole('status')).toBeNull();
    const line = container.firstChild;
    expect(line).toHaveAttribute('aria-hidden', 'true');
    expect(line).toHaveTextContent('');
    expect(line).toHaveClass('animate-pulse', 'motion-reduce:animate-none', 'bg-line', 'h-3.5', 'w-40');
  });
});
