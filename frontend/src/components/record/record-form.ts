import type { LifeStatus, RepeatSighting, Species } from '../../types';

export const MAX_BIRDS = 50;
// Mirrors the backend's default Upload:MaxFileCount — not fetched from the server, since no
// endpoint exposes it today. The server enforces the real limit regardless.
export const MAX_PHOTOS = 5;
// Mirrors Upload:MaxFileSizeBytes and PhotoUploadOptions.AllowedContentTypes — same caveat as
// MAX_PHOTOS above. Checked after compression: compressImage falls back to the original file
// untouched whenever compression fails or doesn't help (an unsupported format like HEIC, a
// decode error, an already-small image), so without this a file that's oversized or in a format
// the backend rejects would sail through to the submit button and only fail once the whole
// sighting is submitted, discarding everything else the observer filled in.
export const MAX_PHOTO_BYTES = 5 * 1024 * 1024;
// Mirrors Upload:MaxBatchSizeBytes.
export const MAX_BATCH_BYTES = 100 * 1024 * 1024;
export const ALLOWED_PHOTO_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

export type RecordMode = 'single' | 'several';
export const recordTabId = (mode: RecordMode) => `record-tab-${mode}`;
export const RECORD_PANEL_ID = 'record-panel';

export interface DraftPhoto {
  id: number;
  file: File;
}

/** One gull being filled in, with the details that are its own. */
export interface BirdDraft {
  id: number;
  ring: string;
  colour: string;
  species: Species;
  status: LifeStatus;
  notes: string;
  photos: DraftPhoto[];
  photoError: string;
  // Kept across failed attempts, even if the details are edited: an earlier attempt may have been
  // saved without the response ever arriving. The API does not compare species, observer name, the
  // notification opt-in or the photos themselves (only their count), so if only those change, the
  // retry succeeds and the originally saved values are kept.
  submissionId?: string;
  /** Why the last batch could not save this gull. */
  failure?: { code?: string; message: string };
  /** Set once a batch has recorded this gull: it is not editable or sent again. */
  saved?: { publicId: string; spotId: number };
}

/**
 * Whether a failed gull has to be corrected or removed before saving again. A server problem, or
 * a missing answer, leaves nothing to correct.
 */
export const blocksSaving = (bird: BirdDraft): boolean =>
  bird.failure?.code !== undefined && bird.failure.code !== 'unexpected_error';

/** Applies changes to one gull, computed from its latest state. */
export type BirdUpdate = (change: (bird: BirdDraft) => Partial<BirdDraft>) => void;

let lastId = 0;
export const nextDraftId = (): number => ++lastId;

export const blankBird = (colour: string, repeat?: Partial<RepeatSighting>): BirdDraft => ({
  id: nextDraftId(),
  ring: repeat?.ring ?? '',
  colour: repeat?.colour ?? colour,
  species: repeat?.species ?? 'Lesser Black-backed Gull',
  status: 'Alive',
  notes: '',
  photos: [],
  photoError: '',
});

// randomUUID only exists in secure contexts and newer browsers. Without it the sighting is sent
// with no id, which is better than not being able to send it at all.
export const createSubmissionId = (): string | undefined => globalThis.crypto?.randomUUID?.();
