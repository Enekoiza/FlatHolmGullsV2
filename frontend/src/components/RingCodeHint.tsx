/** Accepted colour ring code shapes, shared between "Record a sighting" and "Track". */
export const RING_CODE_HINT = 'F:J64, F:654, F:6JK, J64, 654 or 6JK';

/**
 * Informational, non-blocking tooltip listing the accepted colour ring code formats. Shown on
 * focus rather than tied to whether the current value is valid — it's a hint, not an error.
 */
export function RingCodeHint({ open }: { open: boolean }) {
  if (!open) return null;

  return (
    <div className="absolute bottom-full left-0 z-20 mb-2 w-max max-w-[260px] rounded-lg border border-line-2 bg-white px-3 py-2 text-[12.5px] font-medium text-slate-2 shadow-[0_6px_18px_rgba(20,38,47,0.18)]">
      Accepted formats: {RING_CODE_HINT}.
      <span className="absolute left-6 top-full -mt-[5px] h-2.5 w-2.5 rotate-45 border-b border-r border-line-2 bg-white" />
    </div>
  );
}
