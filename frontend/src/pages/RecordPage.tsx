import { useCallback, useEffect, useRef, useState } from 'react';
import type { ChangeEvent, FormEvent } from 'react';
import type { LifeStatus, Sighting, SightingForm, Species } from '../types';
import { FH, todayIso } from '../utils';
import { RecordMap } from '../maps';
import { ImageIcon } from '../components/icons';

const LABEL = 'mb-1.5 block text-[11.5px] font-bold uppercase tracking-[0.05em] text-slate-2';
const INPUT =
  'w-full rounded-[10px] border border-line-2 bg-white px-[13px] py-[11px] text-[14px] text-ink outline-none focus:border-teal';
const MONO_INPUT = `${INPUT} font-mono`;
const ERROR = 'mt-[5px] text-[12.5px] text-[#c0392b]';
// Both "F:J64" (prefixed) and "J64" (bare) are legitimate stored forms. Three code shapes are
// accepted: letter+2 digits (J64), 3 digits (654), and digit+2 letters (6JK) — each optionally
// preceded by a "<scheme letter>:" prefix.
const RING_CODE_RE = /^([A-Za-z]:)?([A-Za-z0-9][0-9]{2}|[0-9][A-Za-z]{2})$/;
const RING_CODE_HINT = 'F:J64, F:654, F:6JK, J64, 654 or 6JK';

export interface SubmitPayload {
  ring: string;
  colour: string;
  species: Species;
  date: string;
  status: LifeStatus;
  observer: string;
  email: string;
  notes: string;
  photo: File | null;
  sighting: Sighting;
}

const blankForm = (colour: string): SightingForm => ({
  ring: '',
  colour,
  species: 'Lesser Black-backed Gull',
  date: '',
  lat: '',
  lon: '',
  observer: '',
  email: '',
  notes: '',
  photo: '',
  status: 'Alive',
});

type Errors = Partial<Record<'ring' | 'colour' | 'date' | 'coords', string>>;

export function RecordPage({
  onSubmit,
  colours,
}: {
  onSubmit: (payload: SubmitPayload) => Promise<void>;
  colours: string[];
}) {
  const defaultColour = colours.includes('Blue') ? 'Blue' : colours[0] ?? '';
  const [form, setForm] = useState<SightingForm>(() => blankForm(defaultColour));
  const [errors, setErrors] = useState<Errors>({});
  const [photoLabel, setPhotoLabel] = useState('Add a photo (optional)');
  const [photoFile, setPhotoFile] = useState<File | null>(null);
  const [flyTo, setFlyTo] = useState<{ lat: number; lon: number } | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const [blinkMap, setBlinkMap] = useState(false);
  const [ringHintOpen, setRingHintOpen] = useState(false);
  const mapRef = useRef<HTMLDivElement>(null);
  const hasPinRef = useRef(false);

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

  const setPin = useCallback((lat: number, lon: number) => {
    hasPinRef.current = true;
    setForm((f) => ({ ...f, lat: lat.toFixed(4), lon: lon.toFixed(4) }));
    setErrors((prev) => (prev.coords !== undefined ? { ...prev, coords: undefined } : prev));
  }, []);

  const onPhoto = (e: ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0] ?? null;
    setPhotoFile(f);
    setForm((prev) => ({ ...prev, photo: f ? f.name : '' }));
    setPhotoLabel(f ? f.name : 'Add a photo (optional)');
  };

  const parsedLat = parseFloat(form.lat);
  const parsedLon = parseFloat(form.lon);
  const hasPin = !Number.isNaN(parsedLat) && !Number.isNaN(parsedLon);
  const pinLat = hasPin ? parsedLat : null;
  const pinLon = hasPin ? parsedLon : null;
  const coordText = hasPin ? `${parsedLat.toFixed(4)}, ${parsedLon.toFixed(4)}` : 'No pin dropped';

  const ringFormatInvalid = form.ring.trim() !== '' && !RING_CODE_RE.test(form.ring.trim());

  const submit = async (e: FormEvent) => {
    e.preventDefault();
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
        photo: photoFile,
        sighting,
      });
      setForm(blankForm(defaultColour));
      setErrors({});
      setPhotoFile(null);
      setPhotoLabel('Add a photo (optional)');
    } catch (err) {
      setSubmitError(err instanceof Error ? err.message : 'Could not save the sighting. Please try again.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div>
      <div className="mb-5">
        <div className="mb-1.5 text-[12px] font-semibold uppercase tracking-[0.16em] text-[#7a6a4c]">
          Public logbook
        </div>
        <h1 className="m-0 font-serif text-[34px] font-semibold text-ink">Record a sighting</h1>
        <p className="mt-2 max-w-[640px] text-[15px] text-slate">
          Spotted a ringed gull? Log the ring code and drop a pin on the map. Every re-sighting
          helps us trace where our Flat Holm birds travel across the Channel and beyond.
        </p>
      </div>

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
                {ringHintOpen && (
                  <div className="absolute bottom-full left-0 z-20 mb-2 w-max max-w-[260px] rounded-lg border border-line-2 bg-white px-3 py-2 text-[12.5px] font-medium text-slate-2 shadow-[0_6px_18px_rgba(20,38,47,0.18)]">
                    Accepted formats: {RING_CODE_HINT}.
                    <span className="absolute left-6 top-full -mt-[5px] h-2.5 w-2.5 rotate-45 border-b border-r border-line-2 bg-white" />
                  </div>
                )}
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
                  onChange={set('email')}
                  placeholder="you@example.com"
                  maxLength={255}
                  className={INPUT}
                />
              </div>
            </div>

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
              <label className={LABEL}>Photo</label>
              <label className="flex cursor-pointer items-center gap-[11px] rounded-[10px] border border-dashed border-[#cbbb99] bg-cream-3 px-3.5 py-3 text-[13.5px] text-[#6b7a7d]">
                <ImageIcon />
                <span>{photoLabel}</span>
                <input type="file" accept="image/*" onChange={onPhoto} className="hidden" />
              </label>
            </div>

            {submitError && (
              <div className="rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]">
                {submitError}
              </div>
            )}

            <div className="mt-1 flex items-center gap-3">
              <button
                type="submit"
                disabled={submitting}
                className="cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)] disabled:cursor-not-allowed disabled:opacity-60"
              >
                {submitting ? 'Saving…' : 'Save sighting'}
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
          <div className="flex items-center justify-between px-2 pb-3 pt-1">
            <div className="text-[13.5px] font-semibold text-cream-2">Click the map to drop a pin</div>
            <div className="font-mono text-[12px] text-mist">{coordText}</div>
          </div>
          <div className="h-[520px] w-full overflow-hidden rounded-[11px]">
            <RecordMap lat={pinLat} lon={pinLon} onPick={setPin} flyTo={flyTo} />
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
