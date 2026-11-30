import { afterEach, describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { RecordModeTabs } from './RecordModeTabs';

/** Renders the tabs as they look at the given local time. */
function renderTabsAt(localTime: string) {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(new Date(localTime));
  return render(<RecordModeTabs mode="single" disabled={false} onChange={vi.fn()} />);
}

const oneTab = () => screen.getByRole('tab', { name: 'One gull' });
const severalTab = () => screen.getByRole('tab', { name: 'Several gulls' });

describe('RecordModeTabs new badge', () => {
  afterEach(() => vi.useRealTimers());

  it('badges only the several gulls tab as new before 1 February 2027', () => {
    renderTabsAt('2026-12-15T12:00:00');

    expect(within(severalTab()).getByText('New')).toBeInTheDocument();
    expect(within(oneTab()).queryByText('New')).not.toBeInTheDocument();
  });

  it('drops the badge from 1 February 2027', () => {
    const { unmount } = renderTabsAt('2027-01-31T23:59:59');
    expect(screen.getByText('New')).toBeInTheDocument();
    unmount();

    renderTabsAt('2027-02-01T00:00:00');

    expect(screen.queryByText('New')).not.toBeInTheDocument();
    expect(severalTab()).not.toHaveAccessibleDescription();
  });

  it('shows the badge in white capitals on red at the top right', () => {
    renderTabsAt('2026-12-15T12:00:00');

    expect(screen.getByText('New')).toHaveClass('absolute', '-top-2', '-right-2', 'uppercase', 'text-white', 'bg-[#b8371f]');
    expect(severalTab()).toHaveClass('relative');
  });

  it('keeps the tab name and describes it as new', () => {
    renderTabsAt('2026-12-15T12:00:00');

    expect(severalTab()).toHaveAccessibleDescription('New');
    expect(oneTab()).not.toHaveAccessibleDescription();
  });
});
