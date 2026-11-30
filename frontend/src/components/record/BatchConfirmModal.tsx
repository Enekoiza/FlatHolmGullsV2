import { useId } from 'react';
import type { SightingDetails } from '../../types';
import { Modal } from '../Modal';
import type { BirdDraft } from './record-form';
import { GullSummary, SharedDetails } from './SubmissionDetails';

/** Everything a batch is about to record, for the observer to accept or go back on. */
export function BatchConfirmModal({
  details,
  lat,
  lon,
  birds,
  onCancel,
  onConfirm,
}: {
  details: SightingDetails;
  lat: number;
  lon: number;
  birds: BirdDraft[];
  onCancel: () => void;
  onConfirm: () => void;
}) {
  const titleId = useId();
  // Numbered as on the form, where gulls already saved keep their place.
  const toSave = birds.map((bird, index) => ({ bird, number: index + 1 })).filter(({ bird }) => !bird.saved);

  return (
    <Modal labelledBy={titleId} onClose={onCancel}>
      <div className="border-b border-line-3 px-5 py-4">
        <h2 id={titleId} className="text-[17px] font-semibold text-ink">
          Check your sightings
        </h2>
        <p className="mt-1 text-[13px] text-slate">Nothing is saved until you confirm.</p>
      </div>

      <div className="flex min-h-0 flex-col gap-4 overflow-y-auto px-5 py-4">
        <SharedDetails {...details} lat={lat} lon={lon} />

        <ul className="flex flex-col gap-2.5">
          {toSave.map(({ bird, number }) => (
            <GullSummary key={bird.id} bird={bird} number={number} />
          ))}
        </ul>
      </div>

      <div className="flex flex-wrap justify-end gap-2.5 border-t border-line-3 px-5 py-4">
        <button
          type="button"
          data-autofocus
          onClick={onCancel}
          className="cursor-pointer rounded-[10px] border border-line-2 bg-white px-5 py-2.5 text-[14px] font-medium text-ink"
        >
          Cancel
        </button>
        <button
          type="button"
          onClick={onConfirm}
          className="cursor-pointer rounded-[10px] border border-rust bg-rust px-5 py-2.5 text-[14px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.26)]"
        >
          Confirm and save {toSave.length} gull{toSave.length === 1 ? '' : 's'}
        </button>
      </div>
    </Modal>
  );
}
