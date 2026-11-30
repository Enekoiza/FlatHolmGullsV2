import { RING_CODE_HINT } from '../components/RingCodeHint';
import type { BirdDraft } from '../components/record/record-form';

// Both "F:J64" (prefixed) and "J64" (bare) are legitimate stored forms. Three code shapes are
// accepted: letter+2 digits (J64), 3 digits (654), and digit+2 letters (6JK) — each optionally
// preceded by a "<scheme letter>:" prefix.
const RING_CODE_RE = /^([A-Za-z]:)?([A-Za-z0-9][0-9]{2}|[0-9][A-Za-z]{2})$/;

export type BirdErrors = Partial<Record<'ring' | 'colour', string>>;
export type SharedErrors = Partial<Record<'date' | 'coords', string>>;

// "F:J64" and "J64" name the same ring, as in the API's ColourRingCode.Variants. Any other
// prefix is part of the code: "X:J64" and "J64" are different rings.
const ringKey = (bird: BirdDraft) => `${bird.ring.trim().toUpperCase().replace(/^F:/, '')}|${bird.colour}`;

/**
 * The errors of every gull still to be saved that has any, keyed by the gull's id. Gulls already
 * saved only count when looking for repeats.
 */
export function validateBirds(birds: BirdDraft[]): Record<number, BirdErrors> {
  const result: Record<number, BirdErrors> = {};
  const seen = new Set<string>(birds.filter((b) => b.saved).map(ringKey));

  for (const bird of birds.filter((b) => !b.saved)) {
    const errors: BirdErrors = {};
    const ring = bird.ring.trim();
    if (!bird.colour.trim()) errors.colour = 'Please enter the ring colour.';
    if (!ring) errors.ring = 'Please enter the ring code.';
    else if (!RING_CODE_RE.test(ring)) errors.ring = `Please follow a format similar to this: ${RING_CODE_HINT}.`;
    else {
      const key = ringKey(bird);
      if (seen.has(key)) errors.ring = 'This ring and colour are already in the list.';
      seen.add(key);
    }
    if (Object.keys(errors).length > 0) result[bird.id] = errors;
  }

  return result;
}

export function validateShared(date: string, hasPin: boolean): SharedErrors {
  const errors: SharedErrors = {};
  if (!date) errors.date = 'Please enter the date seen.';
  if (!hasPin) errors.coords = 'Click the map to drop a pin on the location.';
  return errors;
}
