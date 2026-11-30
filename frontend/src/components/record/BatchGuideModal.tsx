import { useId, useState } from 'react';
import { Modal } from '../Modal';
import { BATCH_GUIDE_STEPS } from './batch-guide-steps';

const BUTTON = 'cursor-pointer rounded-[10px] border px-5 py-2.5 text-[14px]';
const PRIMARY = `${BUTTON} border-rust bg-rust font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.26)]`;
const SECONDARY = `${BUTTON} border-line-2 bg-white font-medium text-ink`;

/** Explains, one screenshot at a time, how to record several gulls together. */
export function BatchGuideModal({ onClose }: { onClose: () => void }) {
  const titleId = useId();
  const [index, setIndex] = useState(0);
  const step = BATCH_GUIDE_STEPS[index];
  const last = index === BATCH_GUIDE_STEPS.length - 1;

  return (
    <Modal labelledBy={titleId} onClose={onClose} wide>
      <div className="flex items-baseline justify-between gap-3 border-b border-line-3 px-5 py-4">
        <h2 id={titleId} className="text-[17px] font-semibold text-ink">
          Recording several gulls
        </h2>
        <span className="flex-none text-[12.5px] text-sand">
          Step {index + 1} of {BATCH_GUIDE_STEPS.length}
        </span>
      </div>

      <div className="flex min-h-0 flex-col gap-3 overflow-y-auto px-5 py-4" aria-live="polite">
        <div>
          <h3 className="text-[15px] font-bold text-ink">{step.title}</h3>
          <p className="mt-1 text-[13.5px] text-slate">{step.text}</p>
        </div>
        {/* 1024px is where the form splits into two columns. */}
        <picture>
          <source media="(min-width: 1024px)" srcSet={step.desktopImage} />
          <img
            src={step.image}
            alt={step.alt}
            className="mx-auto max-h-[46vh] w-auto max-w-full rounded-xl border border-line-2 lg:max-h-[62vh]"
          />
        </picture>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-2.5 border-t border-line-3 px-5 py-4">
        {last ? (
          <span />
        ) : (
          <button type="button" onClick={onClose} className="cursor-pointer text-[13.5px] font-semibold text-slate">
            Skip
          </button>
        )}
        <div className="flex gap-2.5">
          {index > 0 && (
            <button type="button" onClick={() => setIndex(index - 1)} className={SECONDARY}>
              Back
            </button>
          )}
          {/* One button for both labels, so it keeps the focus on reaching the last step. */}
          <button
            type="button"
            data-autofocus
            onClick={() => (last ? onClose() : setIndex(index + 1))}
            className={PRIMARY}
          >
            {last ? 'Got it' : 'Next'}
          </button>
        </div>
      </div>
    </Modal>
  );
}
