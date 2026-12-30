import { useCallback, useEffect, useId, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import type { LifeStatus, RepeatSighting, Sighting, SightingDetails, Species } from '../types';
import { FH, formatDms, parseCoordinates } from '../utils';
import { RecordMap } from '../maps';
import { PageHeader } from '../components/PageHeader';
import { ConditionField, NotesField, RingCodeField, RingColourField, SpeciesField } from '../components/record/BirdFields';
import { BatchConfirmModal } from '../components/record/BatchConfirmModal';
import { BatchGuideModal } from '../components/record/BatchGuideModal';
import { BirdList } from '../components/record/BirdList';
import { PhotoPicker } from '../components/record/PhotoPicker';
import { RecordModeTabs } from '../components/record/RecordModeTabs';
import { DateField, ObserverFields } from '../components/record/SharedFields';
import type { ReporterAccount } from '../components/record/SharedFields';
import { LOCKED } from '../components/record/styles';
import {
  MAX_BATCH_BYTES,
  RECORD_PANEL_ID,
  blankBird,
  blocksSaving,
  createSubmissionId,
  recordTabId,
} from '../components/record/record-form';
import type { BirdDraft, BirdUpdate, RecordMode } from '../components/record/record-form';
import { clearObserverDetails, loadObserverDetails, saveObserverDetails } from '../services/observer-details';
import type { ObserverDetails } from '../services/observer-details';
import { validateBirds, validateShared } from '../services/record-validation';
import type { BirdErrors, SharedErrors } from '../services/record-validation';
import { ApiError, SESSION_ENDED } from '../services/api';
import { hasSeenBatchGuide, markBatchGuideSeen } from '../services/batch-guide';
import type { BatchSightingResult, SubmitSightingBatchInput } from '../services/api';
import { isSavedBird } from '../services/submitted-batch';
import type { SubmittedBatch } from '../services/submitted-batch';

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

const blankDetails = (carried?: Partial<ObserverDetails>): SightingDetails => ({
  date: '',
  lat: '',
  lon: '',
  observer: carried?.observer ?? '',
  email: carried?.email ?? '',
  // Never carried over or remembered: it subscribes the observer to emails, so it is always an
  // explicit choice for each sighting.
  notifyOnFutureSightings: false,
});

// The request limit answers with an empty 429, unlike the sighting limit, which explains itself.
const batchErrorMessage = (err: unknown): string => {
  if (err instanceof ApiError && err.status === 429 && !err.code) {
    return 'Too many attempts. Please wait a minute and try again.';
  }
  return err instanceof Error ? err.message : 'Could not save the sightings. Please try again.';
};

// No answer, an unreadable one, or a server error: some gulls may have been saved all the same.
const isOutcomeUnknown = (err: unknown): boolean => !(err instanceof ApiError) || err.status >= 500;

// Not SESSION_ENDED: that one answers a rejected submission. The session can also end after part of a
// batch was saved, or with a request still in flight, so this says nothing about what was saved.
const SIGNED_OUT_NOTICE =
  'Your session has ended. From here on, sightings are sent without your account. To use your account, sign in again in a new tab before saving.';

export function RecordPage({
  account = null,
  onSubmit,
  onSubmitBatch,
  onBatchSaved,
  colours,
  initialValues,
}: {
  account?: ReporterAccount | null;
  onSubmit: (payload: SubmitPayload) => Promise<void>;
  onSubmitBatch: (batch: SubmitSightingBatchInput) => Promise<BatchSightingResult[]>;
  /** Called once no gull of a group is left to save. */
  onBatchSaved: (batch: SubmittedBatch) => void;
  colours: string[];
  initialValues?: Partial<RepeatSighting & ObserverDetails>;
}) {
  const defaultColour = colours.includes('Blue') ? 'Blue' : colours[0] ?? '';
  const [storedDetails] = useState(loadObserverDetails);
  const [rememberDetails, setRememberDetails] = useState(storedDetails !== null);
  // Values carried over from the previous sighting win over the stored ones.
  const [details, setDetails] = useState<SightingDetails>(() => blankDetails({ ...storedDetails, ...initialValues }));
  // The "One gull" form edits the first of these.
  const [birds, setBirds] = useState<BirdDraft[]>(() => [blankBird(defaultColour, initialValues)]);
  const [mode, setMode] = useState<RecordMode>('single');
  const [errors, setErrors] = useState<SharedErrors>({});
  const [birdErrors, setBirdErrors] = useState<Record<number, BirdErrors>>({});
  const [processingCount, setProcessingCount] = useState(0);
  const processingPhotos = processingCount > 0;
  const [confirming, setConfirming] = useState(false);
  const [guideOpen, setGuideOpen] = useState(false);
  const [flyTo, setFlyTo] = useState<{ lat: number; lon: number } | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const [canSaveAsNew, setCanSaveAsNew] = useState(false);
  const [unconfirmed, setUnconfirmed] = useState(false);
  const [blinkMap, setBlinkMap] = useState(false);
  const [coordInput, setCoordInput] = useState('');
  const [coordInputError, setCoordInputError] = useState('');
  // A session can end while the form is open. The account's name and email then go into the
  // fields, so that nothing has to be typed again, and the person is told, because from here on the sighting is
  // sent without the account. Adjusted during render, like the menu in Header.
  const [formerAccount, setFormerAccount] = useState(account);
  if (account && account.email !== formerAccount?.email) {
    setFormerAccount(account);
    setSubmitError((prev) => (prev === SIGNED_OUT_NOTICE || prev === SESSION_ENDED ? '' : prev));
  } else if (!account && formerAccount) {
    setFormerAccount(null);
    setDetails((prev) => ({
      ...prev,
      observer: `${formerAccount.firstName} ${formerAccount.surname}`,
      email: formerAccount.email,
    }));
    // A rejected submission may already have set its more specific message.
    setSubmitError((prev) => (prev === SESSION_ENDED ? prev : SIGNED_OUT_NOTICE));
    // That button belongs to the error being replaced.
    setCanSaveAsNew(false);
    // An open batch confirmation could otherwise be accepted without seeing the notice.
    setConfirming(false);
  }
  const mapRef = useRef<HTMLDivElement>(null);
  const blockedHintId = useId();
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
  // from the server — if a gull's selected colour isn't in that real list (e.g. an admin
  // disabled it), the <select> would render with no matching <option> and show blank while
  // still silently submitting the stale value. Reconcile onto a valid choice when that happens.
  if (colours.length > 0 && birds.some((b) => !colours.includes(b.colour))) {
    setBirds((prev) => prev.map((b) => (colours.includes(b.colour) ? b : { ...b, colour: defaultColour })));
  }

  // A shared detail may be what the batch rejected, so correcting one gives every gull another go.
  // These fields are locked as soon as any gull has been saved, and after a batch that got no
  // answer, until a retry gets one or the observer chooses to edit them anyway.
  const clearFailures = useCallback(() => {
    setBirds((prev) => (prev.some((b) => b.failure) ? prev.map((b) => ({ ...b, failure: undefined })) : prev));
  }, []);

  const changeDetails = (change: Partial<SightingDetails>) => {
    clearFailures();
    setDetails((prev) => ({ ...prev, ...change }));
    // Only touch `errors` (and re-render) when there is one to clear.
    if (change.date !== undefined) {
      setErrors((prev) => (prev.date !== undefined ? { ...prev, date: undefined } : prev));
    }
  };

  const updateBird = useCallback((id: number, change: Parameters<BirdUpdate>[0]) => {
    setBirds((prev) => prev.map((b) => (b.id === id ? { ...b, ...change(b) } : b)));
  }, []);

  // Any change to a failed gull counts as correcting it.
  const correctBird = (id: number, change: Parameters<BirdUpdate>[0]) => {
    updateBird(id, (bird) => ({ failure: undefined, ...change(bird) }));
  };

  const editBird = (id: number, change: Partial<BirdDraft>) => {
    correctBird(id, () => change);
    setBirdErrors((prev) => {
      const current = prev[id];
      if (!current) return prev;
      const next = { ...current };
      if (change.ring !== undefined) delete next.ring;
      if (change.colour !== undefined) delete next.colour;
      return { ...prev, [id]: next };
    });
  };

  const addBird = () => setBirds((prev) => [...prev, blankBird(defaultColour)]);

  const removeBird = (id: number) => {
    const remaining = birds.filter((b) => b.id !== id);
    setBirds(remaining);
    finishIfAllSaved(remaining);
  };

  const changeProcessing = useCallback((processing: boolean) => {
    setProcessingCount((count) => count + (processing ? 1 : -1));
  }, []);

  const changeMode = (next: RecordMode) => {
    if (next === mode) return;
    if (next === 'several' && birds.length < 2) addBird();
    if (next === 'several' && !hasSeenBatchGuide()) setGuideOpen(true);
    setMode(next);
    setSubmitError('');
    setCanSaveAsNew(false);
  };

  // Turning the switch off is how an observer withdraws: whatever was stored is deleted at once.
  // Turning it on stores nothing yet; the details are written once a sighting is saved.
  const toggleRememberDetails = () => {
    if (rememberDetails) clearObserverDetails();
    setRememberDetails(!rememberDetails);
  };

  const setPin = useCallback((lat: number, lon: number) => {
    hasPinRef.current = true;
    clearFailures();
    setDetails((prev) => ({ ...prev, lat: lat.toFixed(4), lon: lon.toFixed(4) }));
    setErrors((prev) => (prev.coords !== undefined ? { ...prev, coords: undefined } : prev));
  }, [clearFailures]);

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

  const parsedLat = parseFloat(details.lat);
  const parsedLon = parseFloat(details.lon);
  const hasPin = !Number.isNaN(parsedLat) && !Number.isNaN(parsedLon);
  const pinLat = hasPin ? parsedLat : null;
  const pinLon = hasPin ? parsedLon : null;

  /** Shows what is wrong with the shared details and the given gulls, if anything is. */
  const validate = (toCheck: BirdDraft[]): boolean => {
    const shared = validateShared(details.date, hasPin);
    const perBird = validateBirds(toCheck);
    setErrors(shared);
    setBirdErrors(perBird);
    if (!hasPin) alertMissingPin();
    return Object.keys(shared).length === 0 && Object.keys(perBird).length === 0;
  };

  // The details as they are sent to the API, shared by one gull and several.
  const observer = account ? `${account.firstName} ${account.surname}` : details.observer.trim();
  const email = (account?.email ?? details.email).trim();
  const notifyOnFutureSightings = email !== '' && details.notifyOnFutureSightings;

  const rememberObserver = () => {
    if (rememberDetails && !account) saveObserverDetails({ observer, email });
  };

  // Everything but the observer's name and email is blank for the next sighting.
  const clearSharedDetails = () => {
    setDetails(blankDetails({ observer: details.observer, email: details.email }));
    setErrors({});
    setBirdErrors({});
    setCoordInput('');
    setCoordInputError('');
  };

  const finishIfAllSaved = (group: BirdDraft[]) => {
    if (group.length === 0 || !group.every(isSavedBird)) return;
    onBatchSaved({
      date: details.date,
      lat: +parsedLat.toFixed(4),
      lon: +parsedLon.toFixed(4),
      observer,
      email,
      notifyOnFutureSightings,
      birds: group,
    });
  };

  const save = async ({ asNew = false } = {}) => {
    const bird = birds[0];
    if (!validate([bird])) return;

    const sighting: Sighting = {
      id: `s${Date.now()}`,
      date: details.date,
      time: '',
      location: 'Location pending',
      lat: +parsedLat.toFixed(4),
      lon: +parsedLon.toFixed(4),
      observer: observer || 'Anonymous',
      email,
      note: bird.notes,
      status: 'Pending',
    };

    setSubmitting(true);
    setSubmitError('');
    setCanSaveAsNew(false);
    const submissionId = (asNew ? undefined : bird.submissionId) ?? createSubmissionId();
    updateBird(bird.id, () => ({ submissionId }));
    try {
      await onSubmit({
        ring: bird.ring.trim(),
        colour: bird.colour.trim(),
        species: bird.species,
        date: details.date,
        status: bird.status,
        observer,
        email,
        notes: bird.notes.trim(),
        notifyOnFutureSightings,
        photos: bird.photos.map((p) => p.file),
        sighting,
        submissionId,
      });
      rememberObserver();
      clearSharedDetails();
      setBirds((prev) => [blankBird(defaultColour), ...prev.slice(1)]);
    } catch (err) {
      setSubmitError(err instanceof Error ? err.message : 'Could not save the sighting. Please try again.');
      const code = err instanceof ApiError ? err.code : undefined;
      // The removed sighting's id can never be used again.
      if (code === 'submission_deleted') updateBird(bird.id, () => ({ submissionId: undefined }));
      setCanSaveAsNew(code === 'idempotency_key_reused');
    } finally {
      setSubmitting(false);
    }
  };

  const pending = birds.filter((b) => !b.saved);
  // Once part of a group is saved, the rest has to share its date, location and observer.
  const locked = mode === 'several' && pending.length < birds.length;
  const detailsLocked = locked || unconfirmed;
  const blocked = mode === 'several' && pending.some(blocksSaving);

  /** Asks for confirmation once everything the batch holds is acceptable. */
  const reviewSeveral = () => {
    setSubmitError('');
    if (!validate(birds)) return;

    const photoBytes = pending.flatMap((b) => b.photos).reduce((total, p) => total + p.file.size, 0);
    if (photoBytes > MAX_BATCH_BYTES) {
      setSubmitError('The photos in one batch must total 100 MB or less. Remove some photos and try again.');
      return;
    }

    setConfirming(true);
  };

  const saveSeveral = async () => {
    setConfirming(false);
    const sent = pending.map((b) => ({ ...b, submissionId: b.submissionId ?? createSubmissionId(), failure: undefined }));
    const replace = (changed: BirdDraft[]) =>
      setBirds((prev) => prev.map((b) => changed.find((c) => c.id === b.id) ?? b));
    replace(sent);
    setSubmitting(true);
    try {
      const results = await onSubmitBatch({
        date: details.date,
        lat: +parsedLat.toFixed(4),
        lon: +parsedLon.toFixed(4),
        observer,
        email,
        notifyOnFutureSightings,
        birds: sent.map((b) => ({
          ring: b.ring.trim(),
          colour: b.colour.trim(),
          species: b.species,
          status: b.status,
          notes: b.notes.trim(),
          photos: b.photos.map((p) => p.file),
          submissionId: b.submissionId,
        })),
      });
      setUnconfirmed(false);

      const answered = sent.map((bird, index): BirdDraft => {
        const result = results.find((r) => r.index === index);
        if (result?.saved && result.publicId && result.spotId != null) {
          return { ...bird, saved: { publicId: result.publicId, spotId: result.spotId } };
        }
        const code = result?.code ?? undefined;
        return {
          ...bird,
          // The removed sighting's id can never be used again.
          submissionId: code === 'submission_deleted' ? undefined : bird.submissionId,
          failure: { code, message: result?.message ?? 'This gull could not be saved. Please try again.' },
        };
      });

      replace(answered);
      if (answered.some((b) => b.saved)) rememberObserver();
      finishIfAllSaved(birds.map((b) => answered.find((a) => a.id === b.id) ?? b));
    } catch (err) {
      // Every gull stays, with its id, for the retry. Without an answer some may have been saved,
      // so the shared details stay locked until a retry gets one.
      setSubmitError(batchErrorMessage(err));
      if (isOutcomeUnknown(err)) setUnconfirmed(true);
    } finally {
      setSubmitting(false);
    }
  };

  // Closing it by any route counts as having seen it.
  const closeGuide = () => {
    markBatchGuideSeen();
    setGuideOpen(false);
  };

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (mode === 'several') reviewSeveral();
    else void save();
  };

  const saveAsNew = () => void save({ asNew: true });

  const single = birds[0];
  const singleErrors = birdErrors[single.id] ?? {};
  const several = mode === 'several';
  // The location sent with the batch must not move while it is being saved.
  const pinLocked = detailsLocked || (several && submitting);
  const saveLabel = several ? `Save ${pending.length} gull${pending.length === 1 ? '' : 's'}` : 'Save sighting';

  const dateField = (
    <DateField
      value={details.date}
      error={errors.date}
      disabled={detailsLocked}
      onChange={(date) => changeDetails({ date })}
    />
  );
  const observerFields = (
    <ObserverFields
      account={account}
      details={details}
      onChange={changeDetails}
      rememberDetails={rememberDetails}
      onToggleRememberDetails={toggleRememberDetails}
      severalGulls={several}
      disabled={detailsLocked}
    />
  );

  return (
    <div>
      <PageHeader
        eyebrow="Public logbook"
        title="Record a sighting"
        description="Spotted a ringed gull? Log the ring code and drop a pin on the map. Every re-sighting helps us trace where our Flat Holm birds travel across the Channel and beyond."
      />

      <div className="grid grid-cols-1 items-start gap-[22px] lg:grid-cols-2">
        <div>
          <RecordModeTabs mode={mode} disabled={submitting || processingPhotos || detailsLocked} onChange={changeMode} />
          <div id={RECORD_PANEL_ID} role="tabpanel" aria-labelledby={recordTabId(mode)}>
            <form
              onSubmit={submit}
              className="rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)]"
            >
              <fieldset disabled={several && submitting} className="flex min-w-0 flex-col gap-[15px]">
                {several ? (
                  <>
                    <p className="text-[13px] text-slate">
                      The date, location and observer details apply to every gull below.{' '}
                      <button
                        type="button"
                        onClick={() => setGuideOpen(true)}
                        className="cursor-pointer font-semibold text-teal underline"
                      >
                        How does it work?
                      </button>
                    </p>
                    {dateField}
                    {observerFields}
                    <BirdList
                      birds={birds}
                      colours={colours}
                      errors={birdErrors}
                      processing={processingPhotos}
                      onAdd={addBird}
                      onEdit={editBird}
                      onUpdate={correctBird}
                      onRemove={removeBird}
                      onProcessingChange={changeProcessing}
                    />
                  </>
                ) : (
                  <>
                    <div className="grid grid-cols-1 gap-[13px] sm:grid-cols-2">
                      <RingCodeField
                        value={single.ring}
                        error={singleErrors.ring}
                        onChange={(ring) => editBird(single.id, { ring })}
                      />
                      <SpeciesField value={single.species} onChange={(species) => editBird(single.id, { species })} />
                    </div>

                    <div className="grid grid-cols-1 gap-[13px] sm:grid-cols-2">
                      {dateField}
                      <RingColourField
                        value={single.colour}
                        colours={colours}
                        error={singleErrors.colour}
                        onChange={(colour) => editBird(single.id, { colour })}
                      />
                    </div>

                    {observerFields}
                    <ConditionField value={single.status} onChange={(status) => editBird(single.id, { status })} />
                    <NotesField value={single.notes} onChange={(notes) => editBird(single.id, { notes })} />
                    <PhotoPicker
                      key={single.id}
                      bird={single}
                      onUpdate={(change) => updateBird(single.id, change)}
                      onProcessingChange={changeProcessing}
                    />
                  </>
                )}

                {blocked && (
                  <p
                    id={blockedHintId}
                    role="status"
                    className="rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]"
                  >
                    Correct or remove the gulls in red to save again.
                  </p>
                )}

                {submitError && (
                  <div role="alert" className="rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]">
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

                {unconfirmed && (
                  <div
                    role="status"
                    className="flex flex-col items-start gap-2 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]"
                  >
                    <p>
                      We could not confirm whether these gulls were saved, so the date, location and observer details are
                      locked. Save again without changing them to find out.
                    </p>
                    <p>
                      If you edit them anyway, any gull that was already saved will be reported as saved with different
                      details, and the others will be saved with the new details, so this group could end up split across
                      two dates or places.
                    </p>
                    <button
                      type="button"
                      onClick={() => setUnconfirmed(false)}
                      className="cursor-pointer rounded-[8px] border border-[#9c3a24] bg-white px-3 py-1.5 font-semibold disabled:cursor-not-allowed disabled:opacity-60"
                    >
                      Edit details anyway
                    </button>
                  </div>
                )}

                <div className="mt-1 flex items-center gap-3">
                  <button
                    type="submit"
                    disabled={submitting || processingPhotos || blocked || (several && pending.length === 0)}
                    aria-describedby={blocked ? blockedHintId : undefined}
                    className="cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)] disabled:cursor-not-allowed disabled:opacity-60"
                  >
                    {submitting ? 'Saving…' : processingPhotos ? 'Processing photos…' : saveLabel}
                  </button>
                  <span className="text-[12.5px] text-sand">
                    Fields marked <span className="text-rust">*</span> are required.
                  </span>
                </div>
              </fieldset>
            </form>
          </div>
        </div>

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
                disabled={pinLocked}
                onChange={(e) => {
                  setCoordInput(e.target.value);
                  if (coordInputError) setCoordInputError('');
                }}
                placeholder={`e.g. ${formatDms(FH.lat, FH.lon)} or 36.7509, -4.0527`}
                className={`min-w-0 flex-1 rounded-[8px] border bg-navy-3 px-2.5 py-2 font-mono text-[12.5px] text-cream-2 outline-none placeholder:text-mist focus:border-teal ${
                  coordInputError ? 'border-[#e0836a]' : 'border-white/15'
                } ${LOCKED}`}
              />
              <button
                type="button"
                onClick={handleCoordSearch}
                disabled={pinLocked}
                className={`flex-none cursor-pointer rounded-[8px] border border-teal bg-teal px-3.5 py-2 text-[12.5px] font-semibold text-white ${LOCKED}`}
              >
                Search
              </button>
            </div>
            {coordInputError && <div className="mt-1.5 text-[11.5px] text-[#f0a58f]">{coordInputError}</div>}
          </div>
          <div className="h-[520px] w-full overflow-hidden rounded-[11px]">
            <RecordMap lat={pinLat} lon={pinLon} onPick={handleMapPick} flyTo={flyTo} locked={pinLocked} />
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

      {guideOpen && <BatchGuideModal onClose={closeGuide} />}

      {confirming && (
        <BatchConfirmModal
          details={details}
          lat={+parsedLat.toFixed(4)}
          lon={+parsedLon.toFixed(4)}
          birds={birds}
          onCancel={() => setConfirming(false)}
          onConfirm={() => void saveSeveral()}
        />
      )}
    </div>
  );
}
