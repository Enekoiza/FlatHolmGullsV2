import { useId } from 'react';
import { Link } from 'react-router-dom';
import { PRIMARY_BUTTON, SECONDARY_BUTTON } from '../account/styles';
import { Modal } from '../Modal';

/** Tells a signed-out visitor what creating an account gives them. */
export function AccountIntroModal({ onClose }: { onClose: () => void }) {
  const titleId = useId();

  return (
    <Modal labelledBy={titleId} onClose={onClose}>
      <div className="border-b border-line-3 px-5 py-4">
        <h2 id={titleId} className="text-[17px] font-semibold text-ink">
          New: create a free account
        </h2>
      </div>

      <div className="flex min-h-0 flex-col gap-3 overflow-y-auto px-5 py-4 text-[14px] text-slate">
        <ul className="flex list-disc flex-col gap-2 pl-5">
          <li>Your name and email are filled in for you.</li>
          <li>See the sightings you have sent in one place, including earlier ones sent with the same email address.</li>
        </ul>
        <p>You don&apos;t need an account to record a sighting.</p>
      </div>

      <div className="flex flex-wrap items-center justify-end gap-2.5 border-t border-line-3 px-5 py-4">
        <button type="button" data-autofocus onClick={onClose} className={SECONDARY_BUTTON}>
          Not now
        </button>
        <Link to="/register" onClick={onClose} className={PRIMARY_BUTTON}>
          Create an account
        </Link>
      </div>
    </Modal>
  );
}
