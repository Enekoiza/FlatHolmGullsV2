import type { BirdDraft } from '../components/record/record-form';
import type { SightingDetails } from '../types';

/** A gull the batch recorded. */
export type SavedBird = BirdDraft & { saved: NonNullable<BirdDraft['saved']> };

/** Everything recorded from one group of gulls, as shown on the summary page. */
export interface SubmittedBatch extends Omit<SightingDetails, 'lat' | 'lon'> {
  lat: number;
  lon: number;
  birds: SavedBird[];
}

// Kept in memory only: it holds the observer's details and photos, which must not reach the
// browser history or storage. A reload forgets it.
let latest: SubmittedBatch | null = null;

export function setSubmittedBatch(batch: SubmittedBatch): void {
  latest = batch;
}

export function getSubmittedBatch(): SubmittedBatch | null {
  return latest;
}

export const isSavedBird = (bird: BirdDraft): bird is SavedBird => bird.saved !== undefined;
