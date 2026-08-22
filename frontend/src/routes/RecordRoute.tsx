import { useNavigate } from 'react-router-dom';
import * as api from '../services/api';
import { PageMeta } from '../components/PageMeta';
import { RecordPage } from '../pages/RecordPage';
import type { SubmitPayload } from '../pages/RecordPage';

export function RecordRoute({ colours }: { colours: string[] }) {
  const navigate = useNavigate();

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

    const path = result.colourRingCode
      ? `/bird/${encodeURIComponent(result.colourRingCode)}${
          result.colourRingColour ? `?colour=${encodeURIComponent(result.colourRingColour)}` : ''
        }`
      : `/bird/${encodeURIComponent(result.publicId)}`;

    navigate(path, {
      state: { newSpotId: result.spotId },
    });
  };

  return (
    <>
      <PageMeta
        title="Record a sighting"
        description="Report a sighting of a colour-ringed Lesser Black-backed Gull from the Flat Holm Ringing Group in the Bristol Channel."
        path="/"
      />
      <RecordPage onSubmit={submitSighting} colours={colours} />
    </>
  );
}
