import { useCallback, useEffect, useRef, useState } from 'react';
import type { ChangeEvent, FormEvent } from 'react';
import { Link } from 'react-router-dom';
import type { LifeStatus, RepeatSighting, Sighting, SightingForm, Species } from '../types';
import { FH, compressImage, formatDms, parseCoordinates, todayIso } from '../utils';
import { RecordMap } from '../maps';
import { CloseIcon, ImageIcon } from '../components/icons';
import { RingCodeHint, RING_CODE_HINT } from '../components/RingCodeHint';
import { Switch } from '../components/Switch';
import { PageHeader } from '../components/PageHeader';
import { clearObserverDetails, loadObserverDetails, saveObserverDetails } from '../services/observer-details';
import type { ObserverDetails } from '../services/observer-details';
import { ApiError } from '../services/api';

const LABEL = 'mb-1.5 block text-[11.5px] font-bold uppercase tracking-[0.05em] text-slate-2';
const INPUT =
  'w-full rounded-[10px] border border-line-2 bg-white px-[13px] py-[11px] text-[14px] text-ink outline-none focus:border-teal';
const MONO_INPUT = `${INPUT} font-mono`;
const ERROR = 'mt-[5px] text-[12.5px] text-[#c0392b]';
// Both "F:J64" (prefixed) and "J64" (bare) are legitimate stored forms. Three code shapes are
// accepted: letter+2 digits (J64), 3 digits (654), and digit+2 letters (6JK) — each optionally
// preceded by a "<scheme letter>:" prefix.
const RING_CODE_RE = /^([A-Za-z]:)?([A-Za-z0-9][0-9]{2}|[0-9][A-Za-z]{2})$/;
// Mirrors the backend's default Upload:MaxFileCount — not fetched from the server, since no
// endpoint exposes it today. The server enforces the real limit regardless.
const MAX_PHOTOS = 5;
// Mirrors Upload:MaxFileSizeBytes and PhotoUploadOptions.AllowedContentTypes — same caveat as
// MAX_PHOTOS above. Checked after compression: compressImage falls back to the original file
// untouched whenever compression fails or doesn't help (an unsupported format like HEIC, a
// decode error, an already-small image), so without this a file that's oversized or in a format
// the backend rejects would sail through to the submit button and only fail once the whole
// sighting is submitted, discarding everything else the observer filled in.
const MAX_PHOTO_BYTES = 5 * 1024 * 1024;
const ALLOWED_PHOTO_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

export interface SubmitPayload {
  ring: string;
  colour: string;
  species: Species;
  date: string;
  status: LifeStatus;
  observer: string;
  email: string;
  notes: string;
  notifyOnFutureSightings: boolean;
  photos: File[];
  sighting: Sighting;
  submissionId?: string;
}

// randomUUID only exists in secure contexts and newer browsers. Without it the sighting is sent
// with no id, which is better than not being able to send it at all.
const createSubmissionId = (): string | undefined => globalThis.crypto?.randomUUID?.();

const blankForm = (colour: string, carried?: Partial<RepeatSighting & ObserverDetails>): SightingForm => ({
  ring: '',
  colour,
  species: 'Lesser Black-backed Gull',
  date: '',
  lat: '',
  lon: '',
  observer: '',
  email: '',
  notes: '',
  status: 'Alive',
  // Never carried over or remembered: it subscribes the observer to emails, so it is always an
  // explicit choice for each sighting.
  notifyOnFutureSightings: false,
  ...carried,
});

type Errors = Partial<Record<'ring' | 'colour' | 'date' | 'coords', string>>;

export function RecordPage({
  onSubmit,
  colours,
  initialValues,
}: {
  onSubmit: (payload: SubmitPayload) => Promise<void>;
  colours: string[];
  initialValues?: RepeatSighting & Partial<ObserverDetails>;
}) {
  const defaultColour = colours.includes('Blue') ? 'Blue' : colours[0] ?? '';
  const [storedDetails] = useState(loadObserverDetails);
  const [rememberDetails, setRememberDetails] = useState(storedDetails !== null);
  // Values carried over from the previous sighting win over the stored ones.
  const [form, setForm] = useState<SightingForm>(() =>
    blankForm(defaultColour, { ...storedDetails, ...initialValues }),
  );
  const [errors, setErrors] = useState<Errors>({});
  const [photos, setPhotos] = useState<{ id: number; file: File }[]>([]);
  const [processingPhotos, setProcessingPhotos] = useState(false);
  const [photoError, setPhotoError] = useState('');
  const nextPhotoId = useRef(0);
  const [flyTo, setFlyTo] = useState<{ lat: number; lon: number } | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const [canSaveAsNew, setCanSaveAsNew] = useState(false);
  const [blinkMap, setBlinkMap] = useState(false);
  const [ringHintOpen, setRingHintOpen] = useState(false);
  const [coordInput, setCoordInput] = useState('');
  const [coordInputError, setCoordInputError] = useState('');
  const mapRef = useRef<HTMLDivElement>(null);
  const hasPinRef = useRef(false);
  // Kept across failed attempts, even if the details are edited: an earlier attempt may have been
  // saved without the response ever arriving. The API does not compare species, observer name, the
  // notification opt-in or the photos themselves (only their count), so if only those change, the
  // retry succeeds and the originally saved values are kept.
  const submissionIdRef = useRef<string | undefined>(undefined);

  const alertMissingPin = () => {
    if (typeof window !== 'undefined' && window.innerWidth < 1024) {
      mapRef.current?.scrollIntoView({ behavior: 'smooth', block: 'center' });
    } else {
      setBlinkMap(false);
      requestAnimationFrame(() => setBlinkMap(true));
    }
  };

  useEffect(() => {
    if (!navigator.geolocation) return;
    let cancelled = false;
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        // Geolocation can resolve well after mount; if the user has already dropped a pin by
        // then, flying the map away to their device location would yank it off their chosen spot.
        if (!cancelled && !hasPinRef.current) {
          setFlyTo({ lat: pos.coords.latitude, lon: pos.coords.longitude });
        }
      },
      () => {},
      { enableHighAccuracy: true, timeout: 10000 },
    );
    return () => {
      cancelled = true;
    };
  }, []);

  // `colours` starts as a hardcoded all-enabled list and is replaced once the real list loads
  // from the server — if the form's selected colour isn't in that real list (e.g. an admin
  // disabled it), the <select> would render with no matching <option> and show blank while
  // still silently submitting the stale value. Reconcile onto a valid choice when that happens.
  useEffect(() => {
    if (colours.length === 0) return;
    setForm((f) => (colours.includes(f.colour) ? f : { ...f, colour: colours.includes('Blue') ? 'Blue' : colours[0] }));
  }, [colours]);

  const set = (k: keyof SightingForm) => (e: ChangeEvent<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>) => {
    const v = e.target.value;
    setForm((f) => ({ ...f, [k]: v }));
    // Only touch `errors` (and re-render) when this field actually has one to clear — checking
    // `k in errors` stays true forever once a key is ever set to `undefined`, so every
    // subsequent keystroke was dispatching a redundant update.
    setErrors((prev) => (prev[k as keyof Errors] !== undefined ? { ...prev, [k]: undefined } : prev));
  };

  // Turning the switch off is how an observer withdraws: whatever was stored is deleted at once.
  // Turning it on stores nothing yet; the details are written once a sighting is saved.
  const toggleRememberDetails = () => {
    if (rememberDetails) clearObserverDetails();
    setRememberDetails(!rememberDetails);
  };

  const setPin = useCallback((lat: number, lon: number) => {
    hasPinRef.current = true;
    setForm((f) => ({ ...f, lat: lat.toFixed(4), lon: lon.toFixed(4) }));
    setErrors((prev) => (prev.coords !== undefined ? { ...prev, coords: undefined } : prev));
  }, []);

  // Clicking or dragging the map is the map -> field direction: the coordinates field always
  // shows the DMS form of wherever the pin landed.
  const handleMapPick = useCallback(
    (lat: number, lon: number) => {
      setPin(lat, lon);
      setCoordInput(formatDms(lat, lon));
      setCoordInputError('');
    },
    [setPin],
  );

  // The field -> map direction: parsed when the user presses Search (not on every keystroke or
  // on blur) and, unlike the map pick above, the typed text is left exactly as the user entered
  // it rather than reformatted.
  const handleCoordSearch = () => {
    if (coordInput.trim() === '') {
      setCoordInputError('');
      return;
    }
    const parsed = parseCoordinates(coordInput);
    if (!parsed) {
      setCoordInputError('Use decimal (36.7509, -4.0527) or DMS (40°38\'49.0"N 8°45\'26.0"W) format.');
      return;
    }
    setCoordInputError('');
    setPin(parsed.lat, parsed.lon);
    setFlyTo({ lat: parsed.lat, lon: parsed.lon });
  };

  const onPhoto = async (e: ChangeEvent<HTMLInputElement>) => {
    const selected = Array.from(e.target.files ?? []);
    e.target.value = ''; // lets the same file(s) be picked again later
    if (selected.length === 0) return;

    const room = MAX_PHOTOS - photos.length;
    const accepted = selected.slice(0, room);
    // Collected rather than set immediately: the room-limit message would otherwise be
    // overwritten below by the post-compression rejection message (or vice versa), silently
    // dropping whichever one lost the race instead of telling the observer about both.
    const messages: string[] = [];
    if (selected.length > accepted.length) {
      messages.push(`You can attach up to ${MAX_PHOTOS} photos.`);
    }
    if (accepted.length === 0) {
      setPhotoError(messages.join(' '));
      return;
    }

    setProcessingPhotos(true);
    try {
      // Sequential rather than Promise.all: each compressImage call decodes a full-resolution
      // camera photo (12-48MP) via createImageBitmap + canvas — running up to MAX_PHOTOS of
      // those at once risks a memory/CPU spike on exactly the kind of device (a phone, in the
      // field) this form targets.
      const compressed: File[] = [];
      for (const f of accepted) {
        compressed.push(await compressImage(f));
      }

      const usable: File[] = [];
      const rejectedNames: string[] = [];
      for (const file of compressed) {
        if (file.size > MAX_PHOTO_BYTES || !ALLOWED_PHOTO_TYPES.includes(file.type)) {
          rejectedNames.push(file.name);
        } else {
          usable.push(file);
        }
      }

      if (rejectedNames.length > 0) {
        messages.push(
          `${rejectedNames.join(', ')} couldn't be attached — photos must be JPEG, PNG or WebP and 5MB or smaller.`,
        );
      }
      setPhotoError(messages.join(' '));
      // Only when something was actually accepted: an empty spread still creates a fresh array
      // identity, which would otherwise churn the thumbnail-strip effect below (revoking and
      // recreating every existing object URL) for a state update that changed nothing.
      if (usable.length > 0) {
        setPhotos((prev) => [...prev, ...usable.map((file) => ({ id: nextPhotoId.current++, file }))]);
      }
    } finally {
      setProcessingPhotos(false);
    }
  };

  const removePhoto = (id: number) => {
    setPhotos((prev) => prev.filter((p) => p.id !== id));
    setPhotoError('');
  };

  // One object URL per photo, for the thumbnail strip. Created and revoked together in a
  // single effect — creating them in useMemo would leak blob URLs, since React may discard a
  // memo's result (e.g. Strict Mode's double-invoke in development) without ever running the
  // cleanup that would otherwise revoke it.
  const [photoPreviews, setPhotoPreviews] = useState<Map<number, string>>(new Map());

  useEffect(() => {
    const map = new Map<number, string>();
    for (const p of photos) {
      map.set(p.id, URL.createObjectURL(p.file));
    }
    setPhotoPreviews(map);
    return () => {
      map.forEach((url) => URL.revokeObjectURL(url));
    };
  }, [photos]);

  const parsedLat = parseFloat(form.lat);
  const parsedLon = parseFloat(form.lon);
  const hasPin = !Number.isNaN(parsedLat) && !Number.isNaN(parsedLon);
  const pinLat = hasPin ? parsedLat : null;
  const pinLon = hasPin ? parsedLon : null;

  const ringFormatInvalid = form.ring.trim() !== '' && !RING_CODE_RE.test(form.ring.trim());

  const save = async () => {
    const next: Errors = {};
    if (!form.colour.trim()) next.colour = 'Please enter the ring colour.';
    if (!form.ring.trim()) next.ring = 'Please enter the ring code.';
    else if (ringFormatInvalid) next.ring = `Please follow a format similar to this: ${RING_CODE_HINT}.`;
    if (!form.date) next.date = 'Please enter the date seen.';
    if (!hasPin) next.coords = 'Click the map to drop a pin on the location.';
    if (Object.keys(next).length) {
      setErrors(next);
      if (!hasPin) alertMissingPin();
      return;
    }

    const sighting: Sighting = {
      id: `s${Date.now()}`,
      date: form.date,
      time: '',
      location: 'Location pending',
      lat: +parsedLat.toFixed(4),
      lon: +parsedLon.toFixed(4),
      observer: form.observer.trim() || 'Anonymous',
      email: form.email,
      note: form.notes,
      status: 'Pending',
    };

    setSubmitting(true);
    setSubmitError('');
    setCanSaveAsNew(false);
    submissionIdRef.current ??= createSubmissionId();
    try {
      await onSubmit({
        ring: form.ring.trim(),
        colour: form.colour.trim(),
        species: form.species,
        date: form.date,
        status: form.status,
        observer: form.observer.trim(),
        email: form.email.trim(),
        notes: form.notes.trim(),
        notifyOnFutureSightings: form.email.trim() !== '' && form.notifyOnFutureSightings,
        photos: photos.map((p) => p.file),
        sighting,
        submissionId: submissionIdRef.current,
      });
      submissionIdRef.current = undefined;
      if (rememberDetails) {
        saveObserverDetails({ observer: form.observer.trim(), email: form.email.trim() });
      }
      setForm(blankForm(defaultColour, { observer: form.observer, email: form.email }));
      setErrors({});
      setPhotos([]);
      setPhotoError('');
      setCoordInput('');
      setCoordInputError('');
    } catch (err) {
      setSubmitError(err instanceof Error ? err.message : 'Could not save the sighting. Please try again.');
      const code = err instanceof ApiError ? err.code : undefined;
      // The removed sighting's id can never be used again.
      if (code === 'submission_deleted') submissionIdRef.current = undefined;
      setCanSaveAsNew(code === 'idempotency_key_reused');
    } finally {
      setSubmitting(false);
    }
  };

  const submit = (e: FormEvent) => {
    e.preventDefault();
    void save();
  };

  const saveAsNew = () => {
    submissionIdRef.current = undefined;
    void save();
  };

  return (
    <div>
      <PageHeader
        eyebrow="Public logbook"
        title="Record a sighting"
        description="Spotted a ringed gull? Log the ring code and drop a pin on the map. Every re-sighting helps us trace where our Flat Holm birds travel across the Channel and beyond."
      />

      <div className="grid grid-cols-1 items-start gap-[22px] lg:grid-cols-2">
        <form
          onSubmit={submit}
          className="rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)]"
        >
          <div className="flex flex-col gap-[15px]">
            <div className="grid grid-cols-1 gap-[13px] sm:grid-cols-2">
              <div className="relative">
                <label className={LABEL}>
                  Colour ring code <span className="text-rust">*</span>
                </label>
                <RingCodeHint open={ringHintOpen} />
                <input
                  value={form.ring}
                  onChange={(e) => {
                    setForm((f) => ({ ...f, ring: e.target.value.toUpperCase() }));
                    if (errors.ring) setErrors((prev) => ({ ...prev, ring: undefined }));
                  }}
                  onFocus={() => setRingHintOpen(true)}
                  onBlur={() => setRingHintOpen(false)}
                  placeholder="e.g. F:J64, F:654 or 6JK"
                  className={`${MONO_INPUT} text-[14.5px] ${errors.ring ? '!border-[#c0392b] focus:!border-[#c0392b]' : ''}`}
                />
                {errors.ring && <div className={ERROR}>{errors.ring}</div>}
              </div>
              <div>
                <label className={LABEL}>Species</label>
                {/* Deliberately only these two — Great Black-backed Gull is a supported
                    Species value elsewhere (types, API, dot colours) but isn't offered here
                    on the public form yet. */}
                <select value={form.species} onChange={set('species')} className={INPUT}>
                  <option>Lesser Black-backed Gull</option>
                  <option>Herring Gull</option>
                </select>
              </div>
            </div>

            <div className="grid grid-cols-1 gap-[13px] sm:grid-cols-2">
              <div>
                <label className={LABEL}>
                  Date seen <span className="text-rust">*</span>
                </label>
                <input type="date" value={form.date} onChange={set('date')} max={todayIso()} className={`${INPUT} py-2.5`} />
                {errors.date && <div className={ERROR}>{errors.date}</div>}
              </div>
              <div>
                <label className={LABEL}>
                  Ring colour <span className="text-rust">*</span>
                </label>
                <select value={form.colour} onChange={set('colour')} className={INPUT}>
                  {colours.map((c) => (
                    <option key={c} value={c}>
                      {c}
                    </option>
                  ))}
                </select>
                {errors.colour && <div className={ERROR}>{errors.colour}</div>}
              </div>
            </div>

            <div className="grid grid-cols-1 gap-[13px] sm:grid-cols-2">
              <div>
                <label className={LABEL}>Observer name</label>
                <input
                  value={form.observer}
                  onChange={set('observer')}
                  placeholder="Your name"
                  maxLength={255}
                  className={INPUT}
                />
              </div>
              <div>
                <label className={LABEL}>Email</label>
                <input
                  type="email"
                  value={form.email}
                  onChange={(e) => {
                    const v = e.target.value;
                    setForm((f) => ({ ...f, email: v, notifyOnFutureSightings: v.trim() === '' ? false : f.notifyOnFutureSightings }));
                  }}
                  placeholder="you@example.com"
                  maxLength={255}
                  className={INPUT}
                />
              </div>
            </div>

            <div className="flex items-start gap-3 text-[13px] text-slate">
              <Switch
                checked={rememberDetails}
                onChange={toggleRememberDetails}
                aria-labelledby="remember-details-label"
              />
              <span>
                <span id="remember-details-label">
                  Remember my name and email on this device. Remembering them doesn&apos;t send them anywhere.
                </span>{' '}
                <Link to="/privacy" className="font-semibold text-teal underline">
                  Privacy
                </Link>
              </span>
            </div>

            {form.email.trim() !== '' && (
              <label className="flex cursor-pointer items-start gap-2.5 rounded-[10px] border border-line-2 bg-cream-3 px-3.5 py-3 text-[13px] text-slate">
                <input
                  type="checkbox"
                  checked={form.notifyOnFutureSightings}
                  onChange={(e) => {
                    const checked = e.target.checked;
                    setForm((f) => ({ ...f, notifyOnFutureSightings: checked }));
                  }}
                  className="mt-0.5 h-4 w-4 flex-none cursor-pointer accent-rust"
                />
                <span>
                  Email me at <strong className="text-ink">{form.email.trim()}</strong> whenever someone else reports
                  a new sighting of this gull.
                </span>
              </label>
            )}

            <div>
              <label className={LABEL}>Bird condition</label>
              <div className="inline-flex rounded-[10px] border border-line-2 bg-white p-1">
                {(['Alive', 'Dead'] as const).map((s) => {
                  const active = form.status === s;
                  const activeClass =
                    s === 'Alive'
                      ? 'bg-[#1c6b4a] text-white shadow-sm'
                      : 'bg-[#b8371f] text-white shadow-sm';
                  return (
                    <button
                      key={s}
                      type="button"
                      onClick={() => setForm((f) => ({ ...f, status: s }))}
                      aria-pressed={active}
                      className={`cursor-pointer rounded-[7px] px-5 py-2 text-[13.5px] font-semibold transition-colors ${
                        active ? activeClass : 'text-slate'
                      }`}
                    >
                      {s}
                    </button>
                  );
                })}
              </div>
            </div>

            <div>
              <label className={LABEL}>Condition / behaviour notes</label>
              <textarea
                value={form.notes}
                onChange={set('notes')}
                rows={3}
                maxLength={2000}
                placeholder="Plumage, behaviour, company, any injuries…"
                className={`${INPUT} resize-y`}
              />
            </div>

            <div>
              <label className={LABEL}>Photos</label>
              <label
                className={`flex items-center gap-[11px] rounded-[10px] border border-dashed border-[#cbbb99] bg-cream-3 px-3.5 py-3 text-[13.5px] text-[#6b7a7d] ${
                  processingPhotos || photos.length >= MAX_PHOTOS ? 'cursor-not-allowed opacity-60' : 'cursor-pointer'
                }`}
              >
                <ImageIcon />
                <span>
                  {processingPhotos
                    ? 'Processing…'
                    : photos.length > 0
                      ? `${photos.length} of ${MAX_PHOTOS} photo${photos.length === 1 ? '' : 's'} added`
                      : `Add photos (optional, up to ${MAX_PHOTOS})`}
                </span>
                <input
                  type="file"
                  accept="image/*"
                  multiple
                  onChange={(e) => void onPhoto(e)}
                  disabled={processingPhotos || photos.length >= MAX_PHOTOS}
                  className="hidden"
                />
              </label>
              {photoError && <div className={ERROR}>{photoError}</div>}
              {photos.length > 0 && (
                <div className="mt-2.5 flex flex-wrap gap-2.5">
                  {photos.map((p) => (
                    <div key={p.id} className="relative h-[68px] w-[68px] overflow-hidden rounded-[10px] border border-line-2">
                      <img src={photoPreviews.get(p.id)} alt="" className="h-full w-full object-cover" />
                      <button
                        type="button"
                        onClick={() => removePhoto(p.id)}
                        aria-label="Remove photo"
                        className="absolute right-1 top-1 flex h-5 w-5 cursor-pointer items-center justify-center rounded-full bg-black/60 text-white"
                      >
                        <CloseIcon width={12} height={12} />
                      </button>
                    </div>
                  ))}
                </div>
              )}
            </div>

            {submitError && (
              <div className="rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]">
                {submitError}
                {canSaveAsNew && (
                  <div className="mt-2 flex flex-col items-start gap-2">
                    <span>Your earlier attempt was saved. Saving again will create a second record.</span>
                    <button
                      type="button"
                      onClick={saveAsNew}
                      disabled={submitting || processingPhotos}
                      className="cursor-pointer rounded-[8px] border border-[#9c3a24] bg-white px-3 py-1.5 font-semibold disabled:cursor-not-allowed disabled:opacity-60"
                    >
                      Save as a new sighting
                    </button>
                  </div>
                )}
              </div>
            )}

            <div className="mt-1 flex items-center gap-3">
              <button
                type="submit"
                disabled={submitting || processingPhotos}
                className="cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)] disabled:cursor-not-allowed disabled:opacity-60"
              >
                {submitting ? 'Saving…' : processingPhotos ? 'Processing photos…' : 'Save sighting'}
              </button>
              <span className="text-[12.5px] text-sand">
                Fields marked <span className="text-rust">*</span> are required.
              </span>
            </div>
          </div>
        </form>

        <div
          ref={mapRef}
          onAnimationEnd={() => setBlinkMap(false)}
          className={`sticky top-[130px] scroll-mt-[80px] rounded-2xl border border-navy-edge bg-navy-2 p-3.5 shadow-[0_6px_22px_rgba(20,38,47,0.12)] ${
            blinkMap ? 'animate-fh-blink' : ''
          }`}
        >
          <div className="px-2 pb-3 pt-1">
            <div className="mb-1.5 text-[13.5px] font-semibold text-cream-2">
              Click the map, or type coordinates
            </div>
            <div className="flex gap-2">
              <input
                value={coordInput}
                onChange={(e) => {
                  setCoordInput(e.target.value);
                  if (coordInputError) setCoordInputError('');
                }}
                placeholder={`e.g. ${formatDms(FH.lat, FH.lon)} or 36.7509, -4.0527`}
                className={`min-w-0 flex-1 rounded-[8px] border bg-navy-3 px-2.5 py-2 font-mono text-[12.5px] text-cream-2 outline-none placeholder:text-mist focus:border-teal ${
                  coordInputError ? 'border-[#e0836a]' : 'border-white/15'
                }`}
              />
              <button
                type="button"
                onClick={handleCoordSearch}
                className="flex-none cursor-pointer rounded-[8px] border border-teal bg-teal px-3.5 py-2 text-[12.5px] font-semibold text-white"
              >
                Search
              </button>
            </div>
            {coordInputError && <div className="mt-1.5 text-[11.5px] text-[#f0a58f]">{coordInputError}</div>}
          </div>
          <div className="h-[520px] w-full overflow-hidden rounded-[11px]">
            <RecordMap lat={pinLat} lon={pinLon} onPick={handleMapPick} flyTo={flyTo} />
          </div>
          {errors.coords ? (
            <div className="px-2 pb-1 pt-[11px] text-[12.5px] text-[#f0a58f]">{errors.coords}</div>
          ) : (
            <div className="flex items-center gap-2 px-2 pb-1 pt-[11px] text-[12px] text-mist">
              <span className="inline-block h-3 w-3 rounded-full border-2 border-cream-2 bg-rust" />
              Drag the pin or click the map to set the location. Home colony: Flat Holm, {FH.lat}, −3.1206.
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
