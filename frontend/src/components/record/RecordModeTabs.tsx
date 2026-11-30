import { useId, useRef } from 'react';
import type { KeyboardEvent } from 'react';
import { RECORD_PANEL_ID, recordTabId } from './record-form';
import type { RecordMode } from './record-form';

const TABS: { mode: RecordMode; label: string }[] = [
  { mode: 'single', label: 'One gull' },
  { mode: 'several', label: 'Several gulls' },
];

// Recording several gulls is flagged as new until this moment, in the visitor's local time (no
// "Z" suffix). Safe to delete, with the badge below, once the date has passed.
const SEVERAL_NEW_UNTIL = new Date('2027-02-01T00:00:00');

/** Tabs sitting on top of the sighting form's card. */
export function RecordModeTabs({
  mode,
  disabled,
  onChange,
}: {
  mode: RecordMode;
  disabled: boolean;
  onChange: (mode: RecordMode) => void;
}) {
  const buttons = useRef<Partial<Record<RecordMode, HTMLButtonElement | null>>>({});
  const newBadgeId = useId();
  const showNewBadge = new Date() < SEVERAL_NEW_UNTIL;

  // With two tabs, either arrow moves to the other one.
  const onKeyDown = (e: KeyboardEvent) => {
    const index = TABS.findIndex((t) => t.mode === mode);
    const next =
      e.key === 'ArrowLeft' || e.key === 'ArrowRight'
        ? TABS[(index + 1) % TABS.length]
        : e.key === 'Home'
          ? TABS[0]
          : e.key === 'End'
            ? TABS[TABS.length - 1]
            : undefined;
    if (!next) return;
    e.preventDefault();
    onChange(next.mode);
    buttons.current[next.mode]?.focus();
  };

  return (
    <div role="tablist" aria-label="How many gulls" className="relative z-10 -mb-px flex gap-1 pl-5">
      {TABS.map((tab) => {
        const active = tab.mode === mode;
        const isNew = showNewBadge && tab.mode === 'several';
        return (
          <button
            key={tab.mode}
            ref={(element) => {
              buttons.current[tab.mode] = element;
            }}
            id={recordTabId(tab.mode)}
            type="button"
            role="tab"
            aria-selected={active}
            aria-controls={RECORD_PANEL_ID}
            aria-describedby={isNew ? newBadgeId : undefined}
            tabIndex={active ? 0 : -1}
            disabled={disabled}
            onClick={() => onChange(tab.mode)}
            onKeyDown={onKeyDown}
            className={`relative cursor-pointer rounded-t-xl border border-b-0 border-line px-4 py-2 text-[13.5px] font-semibold disabled:cursor-not-allowed ${
              active ? 'bg-cream text-ink' : 'bg-cream-3 text-slate'
            }`}
          >
            {tab.label}
            {isNew && (
              // Hidden from the tab's name, and read as its description instead.
              <span
                id={newBadgeId}
                aria-hidden="true"
                className="absolute -right-2 -top-2 rounded-full bg-[#b8371f] px-[6px] py-px text-[9.5px] font-bold uppercase leading-[1.5] tracking-[0.04em] text-white"
              >
                New
              </span>
            )}
          </button>
        );
      })}
    </div>
  );
}
