import { useEffect, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { clearCarriedObserver, peekCarriedObserver, setCarriedObserver } from '../services/carried-observer';
import * as api from '../services/api';
import { PageMeta } from '../components/PageMeta';
import { AccountIntroModal } from '../components/record/AccountIntroModal';
import { hasSeenAccountIntro, markAccountIntroSeen } from '../services/account-intro';
import { RecordPage } from '../pages/RecordPage';
import type { ReporterAccount } from '../components/record/SharedFields';
import type { SubmitPayload } from '../pages/RecordPage';
import { setSubmittedBatch } from '../services/submitted-batch';
import type { SubmittedBatch } from '../services/submitted-batch';
import type { RepeatSighting } from '../types';

export function RecordRoute({
  colours,
  account = null,
  offerAccount = false,
}: {
  colours: string[];
  account?: ReporterAccount | null;
  /** Whether this visitor may be told about accounts: nobody is signed in. */
  offerAccount?: boolean;
}) {
  const navigate = useNavigate();
  const navState = useLocation().state as { repeatSighting?: RepeatSighting; recordMore?: boolean } | null;
  const fromState = navState?.repeatSighting;
  const [initialValues] = useState(() => {
    if (fromState) {
      return { ring: fromState.ring, colour: fromState.colour, species: fromState.species, ...peekCarriedObserver() };
    }
    return navState?.recordMore ? (peekCarriedObserver() ?? undefined) : undefined;
  });
  // Clear on every mount, never in a cleanup: the details are meant for exactly one form, and
  // only when it was opened by "Add another" or "Record more sightings" (router state present).
  // Any other visit to the record form discards them.
  useEffect(() => {
    clearCarriedObserver();
  }, []);
  const [introOpen, setIntroOpen] = useState(() => offerAccount && !hasSeenAccountIntro());
  // A sign-in in another tab ends the offer. It must not come back if that session then ends.
  if (introOpen && !offerAccount) setIntroOpen(false);

  // Closing it by any route counts as having seen it.
  const closeIntro = () => {
    markAccountIntroSeen();
    setIntroOpen(false);
  };

  const submitSighting = async ({
    ring,
    colour,
    species,
    date,
    status,
    observer,
    email,
    notes,
    notifyOnFutureSightings,
    photos,
    sighting,
    submissionId,
  }: SubmitPayload) => {
    const result = await api.submitSighting({
      ring,
      colour,
      species,
      date,
      status,
      lat: sighting.lat,
      lon: sighting.lon,
      observer,
      email,
      notes,
      notifyOnFutureSightings,
      photos,
      submissionId,
    });

    // Routed by PublicId — unique to this exact bird — rather than colour ring code, which a
    // reused ring could share with another bird. BirdRecordRoute stays on this URL (it never
    // rewrites an already-safe one), so this is also the sighting's final address.
    // An account's details are never carried over: they must not outlive the session.
    setCarriedObserver(account ? { observer: '', email: '' } : { observer, email });
    void navigate(`/bird/${encodeURIComponent(result.publicId)}`, {
      state: {
        newSpotId: result.spotId,
        repeatSighting: { ring, colour, species } satisfies RepeatSighting,
      },
    });
  };

  // The form stays open while any gull needs correcting; showSummary leaves it.
  const submitBatch = async (batch: api.SubmitSightingBatchInput) => (await api.submitSightingBatch(batch)).results;

  const showSummary = (batch: SubmittedBatch) => {
    setSubmittedBatch(batch);
    void navigate('/submitted');
  };

  return (
    <>
      <PageMeta
        title="Record a sighting"
        description="Report a sighting of a colour-ringed Lesser Black-backed Gull from the Flat Holm Ringing Group in the Bristol Channel."
        path="/"
      />
      <RecordPage
      account={account}
        onSubmit={submitSighting}
        onSubmitBatch={submitBatch}
        onBatchSaved={showSummary}
        colours={colours}
        initialValues={initialValues}
      />
      {introOpen && <AccountIntroModal onClose={closeIntro} />}
    </>
  );
}
