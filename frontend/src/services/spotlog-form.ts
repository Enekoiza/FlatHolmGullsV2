import type { AdminSpotlog, UpdateAdminSpotlogPayload } from './api';

export interface SpotlogEditForm {
  ts: string;
  submissionTs: string;
  latitude: string;
  longitude: string;
  email: string;
  gridRef: string;
  placeName: string;
  age: string;
  notes: string;
  isAlive: boolean;
}

export function blankOrNull(value: string): string | null {
  return value.trim() === '' ? null : value;
}

export function toSpotlogEditForm(s: AdminSpotlog): SpotlogEditForm {
  return {
    ts: s.ts.slice(0, 10),
    submissionTs: s.submissionTs?.slice(0, 10) ?? '',
    latitude: s.latitude.toString(),
    longitude: s.longitude.toString(),
    email: s.email ?? '',
    gridRef: s.gridRef ?? '',
    placeName: s.placeName ?? '',
    age: s.age ?? '',
    notes: s.notes ?? '',
    isAlive: s.isAlive,
  };
}

export function isSpotlogDirty(original: AdminSpotlog, form: SpotlogEditForm): boolean {
  const originalForm = toSpotlogEditForm(original);
  return (Object.keys(originalForm) as (keyof SpotlogEditForm)[]).some((key) => originalForm[key] !== form[key]);
}

// The date input only edits the calendar day, but ts/submissionTs are full timestamps — Ts's
// time-of-day is meaningless (public submissions always write midnight), but SubmissionTs is a
// real clock time used as a tie-break for "which sighting is most recent" (see
// SubmitSightingCommandHandler). If the admin didn't actually change the date, round-tripping
// the original timestamp unchanged (instead of always collapsing to midnight) avoids silently
// discarding that time-of-day on every unrelated edit (e.g. just fixing a typo in Notes).
export function preserveTimeOfDay(originalIso: string | null, editedDateOnly: string): string {
  return originalIso && originalIso.slice(0, 10) === editedDateOnly ? originalIso : editedDateOnly;
}

// `Number('')` is 0 and `Number('51,3')` (a decimal comma, the default on Spanish keyboards) is
// NaN — neither should ever reach the API silently: a NaN latitude/longitude serializes to
// `null` in JSON and would blank out the coordinate without any error shown, and for the
// spotlog form (where the field is required, not nullable) it becomes a cryptic 400. `null`
// return means "blank" (valid for an optional field); `undefined` means "not a valid number".
export function parseCoordinate(value: string): number | null | undefined {
  const trimmed = value.trim();
  if (trimmed === '') return null;
  const parsed = Number(trimmed);
  return Number.isFinite(parsed) ? parsed : undefined;
}

export function toSpotlogPayload(
  original: AdminSpotlog,
  form: SpotlogEditForm,
  latitude: number,
  longitude: number,
): UpdateAdminSpotlogPayload {
  return {
    ts: preserveTimeOfDay(original.ts, form.ts),
    submissionTs: form.submissionTs.trim() === ''
      ? null
      : preserveTimeOfDay(original.submissionTs, form.submissionTs),
    latitude,
    longitude,
    email: blankOrNull(form.email),
    gridRef: blankOrNull(form.gridRef),
    placeName: blankOrNull(form.placeName),
    age: blankOrNull(form.age),
    notes: blankOrNull(form.notes),
    isAlive: form.isAlive,
  };
}
