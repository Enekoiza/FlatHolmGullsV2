import { useId, useLayoutEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import * as api from '../services/api';
import type { AdminSpotlog } from '../services/api';
import { isSpotlogDirty, parseCoordinate, toSpotlogEditForm, toSpotlogPayload } from '../services/spotlog-form';
import type { SpotlogEditForm } from '../services/spotlog-form';
import { DM_INPUT, DM_LABEL } from './form-styles';
import { CloseIcon, TrashIcon } from './icons';

const BUTTON =
  'cursor-pointer rounded-[10px] border px-6 py-2.5 text-[14px] disabled:cursor-not-allowed disabled:opacity-50';
const PRIMARY = `${BUTTON} border-rust bg-rust font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.26)]`;
const SECONDARY = `${BUTTON} border-line-2 bg-white font-medium text-ink`;

interface SightingEditModalProps {
  sighting: AdminSpotlog;
  onClose: () => void;
  onSaved: (saved: AdminSpotlog) => void;
  onDeleted: (spotId: number) => void;
}

export function SightingEditModal({ sighting, onClose, onSaved, onDeleted }: SightingEditModalProps) {
  const [form, setForm] = useState<SpotlogEditForm>(() => toSpotlogEditForm(sighting));
  const [saving, setSaving] = useState(false);
  const [confirmingDelete, setConfirmingDelete] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [error, setError] = useState('');
  const dialogRef = useRef<HTMLDialogElement>(null);
  const pressStartedOnBackdrop = useRef(false);
  const id = useId();
  const dirty = isSpotlogDirty(sighting, form);
  const busy = saving || deleting;
  const { photoCount } = sighting;

  // A layout effect, so that close() runs while the dialog is still in the document and the
  // browser can hand focus back to the card that opened it.
  useLayoutEffect(() => {
    const dialog = dialogRef.current!;
    dialog.showModal();

    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';

    return () => {
      dialog.close();
      document.body.style.overflow = previousOverflow;
    };
  }, []);

  const update = (patch: Partial<SpotlogEditForm>) => setForm((current) => ({ ...current, ...patch }));

  const save = async (e: FormEvent) => {
    e.preventDefault();
    const latitude = parseCoordinate(form.latitude);
    const longitude = parseCoordinate(form.longitude);
    // Both are required here: blank (null) is as unusable as text that is not a number.
    if (typeof latitude !== 'number' || typeof longitude !== 'number') {
      setError('Enter a valid latitude and longitude.');
      return;
    }

    setSaving(true);
    setError('');
    try {
      onSaved(await api.updateAdminSpotlog(sighting.spotId, toSpotlogPayload(sighting, form, latitude, longitude)));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not save this sighting.');
    } finally {
      setSaving(false);
    }
  };

  const remove = async () => {
    setDeleting(true);
    setError('');
    try {
      await api.deleteAdminSpotlog(sighting.spotId);
      onDeleted(sighting.spotId);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not delete this sighting.');
      setConfirmingDelete(false);
    } finally {
      setDeleting(false);
    }
  };

  const textField = (
    key: 'latitude' | 'longitude' | 'placeName' | 'gridRef' | 'email' | 'age',
    label: string,
    mono = false,
  ) => (
    <div>
      <label htmlFor={`${id}-${key}`} className={DM_LABEL}>{label}</label>
      <input
        id={`${id}-${key}`}
        value={form[key]}
        onChange={(e) => update({ [key]: e.target.value })}
        className={mono ? `${DM_INPUT} font-mono` : DM_INPUT}
      />
    </div>
  );

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={`${id}-title`}
      // Escape, like the backdrop, is ignored while there are unsaved edits; Cancel and Close discard them.
      onCancel={(e) => {
        e.preventDefault();
        if (!busy && !dirty) onClose();
      }}
      // Browsers may close a dialog natively despite onCancel (a repeated Escape, for one):
      // reopen it if a request is running or there are unsaved edits, otherwise keep React's state
      // in step.
      onClose={(e) => {
        if (e.currentTarget.open) return;
        if (busy || dirty) e.currentTarget.showModal();
        else onClose();
      }}
      // Only the backdrop reports the dialog itself as the target, because the form fills the dialog
      // box. Requiring the press to start there too ignores a drag, such as a text selection, that
      // ends outside.
      onMouseDown={(e) => {
        pressStartedOnBackdrop.current = e.target === e.currentTarget;
      }}
      onClick={(e) => {
        const fromBackdrop = pressStartedOnBackdrop.current && e.target === e.currentTarget;
        pressStartedOnBackdrop.current = false;
        if (fromBackdrop && !dirty && !busy) onClose();
      }}
      className="m-auto max-h-[85vh] w-[calc(100%-2rem)] max-w-[720px] overflow-hidden rounded-2xl bg-cream p-0 shadow-[0_20px_60px_rgba(6,20,26,0.4)] backdrop:bg-[rgba(11,35,44,0.72)]"
    >
      <form onSubmit={(e) => void save(e)} noValidate className="max-h-[85vh] overflow-y-auto rounded-2xl border border-line p-6">
        <div className="mb-5 flex items-center justify-between gap-3 border-b border-line-3 pb-4">
          <h2 id={`${id}-title`} className="m-0 text-[17px] font-semibold text-ink">
            Sighting of {sighting.sightedDateDisplay}
          </h2>
          <button
            type="button"
            onClick={onClose}
            disabled={busy}
            aria-label="Close"
            className="flex-none cursor-pointer rounded-full border border-line-2 bg-white p-1.5 text-ink-2 disabled:cursor-not-allowed disabled:opacity-50"
          >
            <CloseIcon />
          </button>
        </div>

        <fieldset disabled={busy} className="m-0 grid min-w-0 grid-cols-1 gap-[15px] border-0 p-0 sm:grid-cols-2">
          <div>
            <label htmlFor={`${id}-ts`} className={DM_LABEL}>Date</label>
            <input
              id={`${id}-ts`}
              type="date"
              value={form.ts}
              onChange={(e) => update({ ts: e.target.value })}
              className={DM_INPUT}
            />
          </div>
          <div>
            <label htmlFor={`${id}-status`} className={DM_LABEL}>Status</label>
            <select
              id={`${id}-status`}
              value={form.isAlive ? 'alive' : 'dead'}
              onChange={(e) => update({ isAlive: e.target.value === 'alive' })}
              className={DM_INPUT}
            >
              <option value="alive">Alive</option>
              <option value="dead">Dead</option>
            </select>
          </div>
          {textField('latitude', 'Latitude', true)}
          {textField('longitude', 'Longitude', true)}
          {textField('placeName', 'Place name')}
          {textField('gridRef', 'Grid reference', true)}
          {textField('email', 'Email')}
          {textField('age', 'Age')}
          <div className="sm:col-span-2">
            <label htmlFor={`${id}-notes`} className={DM_LABEL}>Notes</label>
            <textarea
              id={`${id}-notes`}
              value={form.notes}
              onChange={(e) => update({ notes: e.target.value })}
              rows={5}
              className={`${DM_INPUT} resize-y`}
            />
          </div>
        </fieldset>

        {error && (
          <div
            role="alert"
            className="mt-4 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-4 py-2.5 text-[13.5px] text-[#9c3a24]"
          >
            {error}
          </div>
        )}

        <div className="mt-5 flex flex-wrap items-center justify-end gap-3 border-t border-line-3 pt-4">
          {confirmingDelete ? (
            <>
              <span className="mr-auto text-[13.5px] font-medium text-[#9c3a24]">
                {photoCount > 0
                  ? `Delete this sighting and its ${photoCount} photo${photoCount === 1 ? '' : 's'}?`
                  : 'Delete this sighting?'}
              </span>
              <button type="button" onClick={() => setConfirmingDelete(false)} disabled={busy} className={SECONDARY}>
                Keep sighting
              </button>
              <button type="button" onClick={() => void remove()} disabled={busy} className={PRIMARY}>
                {deleting ? 'Deleting…' : 'Confirm delete'}
              </button>
            </>
          ) : (
            <>
              <button
                type="button"
                onClick={() => setConfirmingDelete(true)}
                disabled={busy}
                className="mr-auto flex cursor-pointer items-center gap-2 rounded-[10px] px-3 py-2.5 text-[14px] font-medium text-[#9c3a24] hover:bg-[#fbeae5] disabled:cursor-not-allowed disabled:opacity-50"
              >
                <TrashIcon />
                Delete sighting
              </button>
              <button type="button" onClick={onClose} disabled={busy} className={SECONDARY}>
                Cancel
              </button>
              <button type="submit" disabled={!dirty || busy} className={PRIMARY}>
                {saving ? 'Saving…' : 'Save'}
              </button>
            </>
          )}
        </div>
      </form>
    </dialog>
  );
}
