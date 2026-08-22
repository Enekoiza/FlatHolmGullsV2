import { useEffect, useState } from 'react';
import { useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import * as api from '../services/api';
import type { BirdRecordDto } from '../services/api';
import { PageMeta } from '../components/PageMeta';
import { BirdRecordPage } from '../pages/BirdRecordPage';
import { displayRing } from '../utils';

// The bird's own public-safe URL — colour-ring-code (with colour, when reused) or PublicId —
// never the metal ring. Used both to redirect a legacy metal-ring link to its safe form and as
// this page's canonical URL, so a crawler following an old shared link never indexes the metal
// ring as canonical.
function publicSafePath({ bird }: BirdRecordDto): string {
  if (bird.colourRingCode) {
    const path = `/bird/${encodeURIComponent(bird.colourRingCode)}`;
    return bird.colourRingColour ? `${path}?colour=${encodeURIComponent(bird.colourRingColour)}` : path;
  }
  return `/bird/${encodeURIComponent(bird.publicId)}`;
}

type LoadState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'ready'; record: BirdRecordDto };

interface BirdNavState {
  newSpotId?: number;
  selectedSpotId?: number;
}

export function BirdRecordRoute() {
  const { ring = '' } = useParams();
  const location = useLocation();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const colour = searchParams.get('colour') ?? undefined;
  const [state, setState] = useState<LoadState>({ status: 'loading' });

  useEffect(() => {
    let active = true;
    setState({ status: 'loading' });

    // A colourless bird's page URL is its PublicId — 16 lowercase hex characters, a shape a
    // real metal ring or colour ring code never takes — so that form is routed as publicId.
    // Anything else falls back to metalRing (the backend also retries that as a colour-ring-code
    // match when nothing matches the metal ring, so the frontend doesn't need to guess which kind
    // of ring this is). `colour` disambiguates a colour ring code reused across birds of
    // different colours — without it, the lookup falls back to "most recently ringed", which
    // isn't necessarily the intended bird.
    const isPublicId = /^[0-9a-f]{16}$/i.test(ring);
    api
      .lookupBird(
        isPublicId ? { publicId: ring.toLowerCase() } : { metalRing: ring, colourRingColour: colour },
      )
      .then((response) => {
        if (!active) return;
        const bird = response.birds[0];
        if (!bird) {
          setState({ status: 'error', message: 'No bird record found for this ring.' });
          return;
        }
        setState({ status: 'ready', record: bird });

        // A legacy metal-ring link (or any URL that isn't already the bird's current
        // public-safe form) is swapped for that safe form — so the metal ring never sits in
        // the address bar, browser history, or gets crawled and indexed as this page's URL.
        const safePath = publicSafePath(bird);
        if (`${location.pathname}${location.search}` !== safePath) {
          navigate(safePath, { replace: true, state: location.state });
        }
      })
      .catch((err) => {
        if (!active) return;
        setState({
          status: 'error',
          message: err instanceof Error ? err.message : 'Could not load this bird record.',
        });
      });

    return () => {
      active = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [ring, colour]);

  const canonicalPath = colour
    ? `/bird/${encodeURIComponent(ring)}?colour=${encodeURIComponent(colour)}`
    : `/bird/${encodeURIComponent(ring)}`;

  if (state.status === 'loading') {
    return (
      <>
        <PageMeta title="Bird record" path={canonicalPath} noindex />
        <div className="py-16 text-center text-[15px] text-slate">Loading bird record…</div>
      </>
    );
  }

  if (state.status === 'error') {
    return (
      <>
        <PageMeta title="Bird record" path={canonicalPath} noindex />
        <div className="py-16 text-center text-[15px] text-[#c0392b]">{state.message}</div>
      </>
    );
  }

  const navState = (location.state as BirdNavState | null) ?? null;
  const { bird } = state.record;
  const ringText = displayRing(bird);

  return (
    <>
      <PageMeta
        title={`${ringText} · ${bird.species ?? 'Gull'} sighting history`}
        description={`Ringing and sighting history for ${ringText}, a ${bird.species ?? 'gull'} ringed on Flat Holm Island in the Bristol Channel.`}
        path={publicSafePath(state.record)}
      />
      <BirdRecordPage
        record={state.record}
        newSpotId={navState?.newSpotId ?? null}
        selectedSpotId={navState?.selectedSpotId ?? null}
      />
    </>
  );
}
