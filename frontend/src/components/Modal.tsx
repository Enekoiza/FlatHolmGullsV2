import { useLayoutEffect, useRef } from 'react';
import type { ReactNode } from 'react';

/**
 * A native modal dialog, open for as long as it is rendered. Escape and a click on the backdrop
 * both ask to close it. An element marked `data-autofocus` receives the focus on opening.
 */
export function Modal({
  labelledBy,
  onClose,
  wide = false,
  children,
}: {
  labelledBy: string;
  onClose: () => void;
  /** Takes more of a large screen, in both directions. */
  wide?: boolean;
  children: ReactNode;
}) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const pressStartedOnBackdrop = useRef(false);

  // A layout effect, so that close() runs while the dialog is still in the document and the
  // browser can hand focus back to the control that opened it.
  useLayoutEffect(() => {
    const dialog = dialogRef.current!;
    dialog.showModal();
    dialog.querySelector<HTMLElement>('[data-autofocus]')?.focus();

    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';

    return () => {
      dialog.close();
      document.body.style.overflow = previousOverflow;
    };
  }, []);

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={labelledBy}
      onCancel={(e) => {
        e.preventDefault();
        onClose();
      }}
      // Browsers may close a dialog natively despite onCancel (a repeated Escape, for one), so
      // React's state is kept in step. A dialog that is open again has nothing to report.
      onClose={(e) => {
        if (!e.currentTarget.open) onClose();
      }}
      // Only the backdrop reports the dialog itself as the target, because the content fills the
      // dialog box. Requiring the press to start there too ignores a drag, such as a text
      // selection, that ends outside.
      onMouseDown={(e) => {
        pressStartedOnBackdrop.current = e.target === e.currentTarget;
      }}
      onClick={(e) => {
        const fromBackdrop = pressStartedOnBackdrop.current && e.target === e.currentTarget;
        pressStartedOnBackdrop.current = false;
        if (fromBackdrop) onClose();
      }}
      className={`m-auto w-[calc(100%-2rem)] max-w-[620px] overflow-hidden rounded-2xl bg-cream p-0 shadow-[0_20px_60px_rgba(6,20,26,0.4)] backdrop:bg-[rgba(11,35,44,0.72)] ${
        wide ? 'max-h-[85vh] lg:max-h-[94vh] lg:max-w-[960px]' : 'max-h-[85vh]'
      }`}
    >
      <div className={`flex max-h-[85vh] flex-col ${wide ? 'lg:max-h-[94vh]' : ''}`}>{children}</div>
    </dialog>
  );
}
