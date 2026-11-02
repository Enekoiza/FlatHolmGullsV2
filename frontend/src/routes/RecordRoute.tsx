import { useLocation, useNavigate } from 'react-router-dom';
import * as api from '../services/api';
import { PageMeta } from '../components/PageMeta';
import { RecordPage } from '../pages/RecordPage';
import type { SubmitPayload } from '../pages/RecordPage';
import type { RepeatSighting } from '../types';

export function RecordRoute({ colours }: { colours: string[] }) {
  const navigate = useNavigate();
  const repeatSighting = (useLocation().state as { repeatSighting?: RepeatSighting } | null)?.repeatSighting;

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
    });

    // Routed by PublicId — unique to this exact bird — rather than colour ring code, which a
    // reused ring could share with another bird. BirdRecordRoute stays on this URL (it never
    // rewrites an already-safe one), so this is also the sighting's final address.
    navigate(`/bird/${encodeURIComponent(result.publicId)}`, {
      state: {
        newSpotId: result.spotId,
        repeatSighting: { ring, colour, species, observer, email } satisfies RepeatSighting,
      },
    });
  };

  return (
    <>
      <PageMeta
        title="Record a sighting"
        description="Report a sighting of a colour-ringed Lesser Black-backed Gull from the Flat Holm Ringing Group in the Bristol Channel."
        path="/"
      />
      <RecordPage onSubmit={submitSighting} colours={colours} initialValues={repeatSighting} />
    </>
  );
}
