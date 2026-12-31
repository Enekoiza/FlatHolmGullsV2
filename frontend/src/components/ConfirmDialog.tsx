import { useId, useState } from 'react';
import type { ReactNode } from 'react';
import { Modal } from './Modal';
import { DANGER_BUTTON, ERROR_TEXT, PRIMARY_BUTTON, SECONDARY_BUTTON } from './account/styles';

/** Asks before doing something. Stays open, showing why, if it cannot be done. */
export function ConfirmDialog({
  title,
  confirmLabel,
  danger = false,
  onConfirm,
  onClose,
  children,
}: {
  title: string;
  confirmLabel: string;
  danger?: boolean;
  onConfirm: () => Promise<void>;
  onClose: () => void;
  children: ReactNode;
}) {
  const titleId = useId();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  const confirm = async () => {
    setBusy(true);
    setError('');
    try {
      await onConfirm();
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'That did not work. Please try again.');
      setBusy(false);
    }
  };

  return (
    <Modal labelledBy={titleId} onClose={onClose}>
      <form
        className="flex flex-col gap-3 overflow-y-auto p-6"
        onSubmit={(e) => {
          e.preventDefault();
          void confirm();
        }}
      >
        <h2 id={titleId} className="text-[18px] font-bold text-ink">
          {title}
        </h2>
        {children}
        {error && (
          <div role="alert" className={ERROR_TEXT}>
            {error}
          </div>
        )}
        <div className="flex flex-wrap justify-end gap-2">
          <button type="button" data-autofocus onClick={onClose} className={SECONDARY_BUTTON}>
            Cancel
          </button>
          <button type="submit" disabled={busy} className={danger ? DANGER_BUTTON : PRIMARY_BUTTON}>
            {confirmLabel}
          </button>
        </div>
      </form>
    </Modal>
  );
}
