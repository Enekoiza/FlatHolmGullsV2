import type { ReactNode } from 'react';

export type SkeletonVariant = 'page' | 'cards' | 'stats' | 'list' | 'table' | 'gallery' | 'sightings';

interface SkeletonProps {
  variant: SkeletonVariant;
  /** Text exposed to screen readers inside the status region; sighted visitors only see the placeholder blocks. */
  label?: string;
  className?: string;
}

const BAR = 'rounded-md bg-line';
const PULSE = 'animate-pulse motion-reduce:animate-none';
const CARD = 'rounded-2xl border border-line bg-cream p-6';

function keys(count: number): number[] {
  return Array.from({ length: count }, (_, index) => index);
}

function TextCard() {
  return (
    <div className={`${CARD} flex flex-col gap-3`}>
      <div className={`${BAR} h-6 w-1/3`} />
      <div className={`${BAR} h-3.5 w-full`} />
      <div className={`${BAR} h-3.5 w-11/12`} />
      <div className={`${BAR} h-3.5 w-3/4`} />
    </div>
  );
}

const SHAPES: Record<SkeletonVariant, { layout: string; blocks: () => ReactNode }> = {
  page: {
    layout: 'flex flex-col gap-5',
    blocks: () => (
      <>
        <div className="flex flex-col gap-3">
          <div className={`${BAR} h-3 w-24`} />
          <div className={`${BAR} h-9 w-64 max-w-full`} />
        </div>
        <TextCard />
        <TextCard />
      </>
    ),
  },
  cards: {
    layout: 'grid grid-cols-1 gap-6 lg:grid-cols-2',
    blocks: () =>
      keys(3).map((key) => (
        <div key={key} className={`${CARD} flex flex-col${key === 2 ? ' lg:col-span-2' : ''}`}>
          <div className={`${BAR} mb-2.5 h-6 w-2/5`} />
          <div className={`${BAR} mb-[26px] h-3.5 w-3/4`} />
          <div className={`${BAR} h-[280px] w-full`} />
        </div>
      )),
  },
  stats: {
    layout: 'flex flex-col gap-[22px]',
    blocks: () => (
      <>
        <div className="grid gap-4 [grid-template-columns:repeat(auto-fit,minmax(180px,1fr))]">
          {keys(5).map((key) => (
            <div key={key} className="flex flex-col gap-2 rounded-[14px] border border-line bg-cream px-5 py-[18px]">
              <div className={`${BAR} h-3 w-24`} />
              <div className={`${BAR} my-1.5 h-10 w-16`} />
              <div className={`${BAR} h-3 w-32`} />
            </div>
          ))}
        </div>
        <div className="flex flex-wrap items-stretch gap-[18px]">
          <div className="flex min-w-0 flex-[1_1_380px] flex-col gap-2.5 rounded-2xl border border-line bg-cream p-3">
            <div className={`${BAR} mx-2 mt-1.5 h-3.5 w-36`} />
            <div className={`${BAR} min-h-[340px] flex-1`} />
          </div>
          <div className="flex min-w-0 flex-[1_1_340px] flex-col gap-3 rounded-2xl border border-line bg-cream px-5 py-[18px]">
            <div className={`${BAR} h-3.5 w-32`} />
            {keys(4).map((key) => (
              <div key={key} className="flex items-center gap-3">
                <div className={`${BAR} h-[38px] w-[38px] flex-none`} />
                <div className={`${BAR} h-3.5 flex-1`} />
              </div>
            ))}
          </div>
        </div>
      </>
    ),
  },
  list: {
    layout: 'flex flex-col gap-5',
    blocks: () => keys(3).map((key) => <TextCard key={key} />),
  },
  table: {
    layout: 'overflow-hidden rounded-[14px] border border-line bg-cream',
    blocks: () =>
      keys(6).map((key) => (
        <div key={key} className="flex gap-4 border-b border-line-3 px-5 py-4 last:border-b-0">
          <div className={`${BAR} h-3.5 w-1/5`} />
          <div className={`${BAR} h-3.5 w-2/5`} />
          <div className={`${BAR} h-3.5 flex-1`} />
        </div>
      )),
  },
  gallery: {
    layout: 'grid grid-cols-2 gap-4 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5',
    blocks: () => keys(10).map((key) => <div key={key} className={`${BAR} aspect-square rounded-[14px]`} />),
  },
  sightings: {
    layout: 'grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-3',
    blocks: () =>
      keys(3).map((key) => (
        <div key={key} className="flex flex-col gap-2 rounded-[14px] border border-line bg-white p-4">
          <div className="flex items-center justify-between gap-3">
            <div className={`${BAR} h-4 w-24`} />
            <div className={`${BAR} h-5 w-14`} />
          </div>
          <div className={`${BAR} h-3.5 w-3/4`} />
          <div className={`${BAR} h-3.5 w-full`} />
          <div className="flex items-center justify-between gap-3 border-t border-line-3 pt-2">
            <div className={`${BAR} h-3 w-32`} />
            <div className={`${BAR} h-3 w-16`} />
          </div>
        </div>
      )),
  },
};

/**
 * Loading placeholder exposed to assistive technology as a status with a text label.
 *
 * The status region mounts together with its label, so most screen readers (NVDA and JAWS in
 * particular) will not speak it automatically; users find it when they navigate to it. Speaking
 * it on load would need a region that already exists in the DOM before the label is inserted.
 */
export function Skeleton({ variant, label = 'Loading…', className = '' }: SkeletonProps) {
  const { layout, blocks } = SHAPES[variant];

  return (
    <div role="status" className={className}>
      <span className="sr-only">{label}</span>
      <div aria-hidden="true" className={`${PULSE} ${layout}`}>
        {blocks()}
      </div>
    </div>
  );
}

/** A single inline placeholder bar for use inside other components. It is decorative only:
 *  pair it with a `Skeleton` (or another status) that announces the loading state. */
export function SkeletonLine({ className = '' }: { className?: string }) {
  return <span aria-hidden="true" className={`inline-block align-middle ${PULSE} ${BAR} ${className}`} />;
}
