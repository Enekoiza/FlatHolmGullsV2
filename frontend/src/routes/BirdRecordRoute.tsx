import { useEffect, useState } from 'react';
import { useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import * as api from '../services/api';
import type { BirdRecordDto } from '../services/api';
import { PageMeta } from '../components/PageMeta';
import { BirdRecordPage } from '../pages/BirdRecordPage';
import { displayRing } from '../utils';
import type { RepeatSighting } from '../types';
import { Skeleton } from '../components/Skeleton';

const PUBLIC_ID_SHAPE = /^[0-9a-f]{16}$/i;

// Colour ring codes are stored/matched prefix-insensitively (see backend ColourRingCode.Variants)
// — "F:J64" and "J64" are the same code. Normalizing this way lets a URL segment be compared
// directly against a resolved bird's stored ColourRingCode.
function normalizeColourCode(code: string): string {
  const trimmed = code.trim().toUpperCase();
  return trimmed.startsWith('F:') ? trimmed.slice(2) : trimmed;
}

// True when `ring` is already a public-safe way to reach this bird — either its own PublicId, or
// its own colour ring code. A colour-ring URL can still be ambiguous (the same code can be reused
// by another bird — LookupBirdQueryHandler's colour-ring match can return more than one row, and
// this component takes the first), but rewriting it can't make it any *less* ambiguous, only trade
// a "prettier" URL for a wrong one — so it's left alone rather than "fixed". Anything else means
// `ring` was the metal ring itself, which must always be rewritten.
function isAlreadyPublicSafe(ring: string, bird: BirdRecordDto['bird']): boolean {
  if (PUBLIC_ID_SHAPE.test(ring)) return true;
  return bird.colourRingCode != null && normalizeColourCode(ring) === normalizeColourCode(bird.colourRingCode);
}

type LoadState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'ready'; record: BirdRecordDto };

interface BirdNavState {
  newSpotId?: number;
  selectedSpotId?: number;
  repeatSighting?: RepeatSighting;
}

export function BirdRecordRoute() {
  const { ring = '' } = useParams();
  const [searchParams] = useSearchParams();
  const colour = searchParams.get('colour') ?? undefined;

  // Keyed so that looking up another bird starts again from the loading state.
  return <BirdLookup key={JSON.stringify([ring, colour])} ring={ring} colour={colour} />;
}

function BirdLookup({ ring, colour }: { ring: string; colour: string | undefined }) {
  const location = useLocation();
  const navigate = useNavigate();
  const [state, setState] = useState<LoadState>({ status: 'loading' });

  useEffect(() => {
    let active = true;

    // A colourless bird's page URL is its PublicId — 16 lowercase hex characters, a shape a
    // real metal ring or colour ring code never takes — so that form is routed as publicId.
    // Anything else falls back to metalRing (the backend also retries that as a colour-ring-code
    // match when nothing matches the metal ring, so the frontend doesn't need to guess which kind
    // of ring this is). `colour` disambiguates a colour ring code reused across birds of
    // different colours — without it, the lookup falls back to "most recently ringed", which
    // isn't necessarily the intended bird.
    const isPublicId = PUBLIC_ID_SHAPE.test(ring);
    api
      .lookupBird(
        isPublicId ? { publicId: ring.toLowerCase() } : { metalRing: ring, colourRingColour: colour },
      )
      .then((response) => {
        if (!active) return;
        const record = response.birds[0];
        if (!record) {
          setState({ status: 'error', message: 'No bird record found for this ring.' });
          return;
        }
        setState({ status: 'ready', record });

        // Only a URL that actually held the metal ring gets rewritten — never a URL that's
        // already public-safe (its own PublicId, or its own colour ring code, both unique to
        // this exact bird). Rewriting a colour-ring URL to a "prettier" canonical form would
        // have to pick between the colour-ring form and PublicId ourselves, and picking colour
        // ring is wrong whenever that code is reused by another bird — this lookup already
        // proved this one request's (code, colour) pair resolved uniquely, but a *different*,
        // less specific URL built from the same code might not. PublicId is always unique, so
        // it's the only safe rewrite target for an actual metal-ring link.
        if (!isAlreadyPublicSafe(ring, record.bird)) {
          const safePath = `/bird/${encodeURIComponent(record.bird.publicId)}`;
          if (`${location.pathname}${location.search}` !== safePath) {
            void navigate(safePath, { replace: true, state: location.state as unknown });
          }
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
    // Only a different bird should trigger a new lookup, not a change of location or navigate.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [ring, colour]);

  const canonicalPath = colour
    ? `/bird/${encodeURIComponent(ring)}?colour=${encodeURIComponent(colour)}`
    : `/bird/${encodeURIComponent(ring)}`;

  if (state.status === 'loading') {
    return (
      <>
        <PageMeta title="Bird record" path={canonicalPath} noindex />
        <Skeleton variant="page" label="Loading bird record…" />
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
        // Always the PublicId form, regardless of which safe URL the visitor is actually on
        // (the address bar is deliberately never rewritten away from an already-safe colour-ring
        // URL — see isAlreadyPublicSafe above). A colour ring code can be reused across birds, so
        // it isn't a stable canonical target; PublicId is unique by construction and is the one
        // form every path to this bird should agree is *the* canonical URL, so a crawler doesn't
        // index the same page under several different, non-equivalent addresses.
        path={`/bird/${encodeURIComponent(bird.publicId)}`}
      />
      <BirdRecordPage
        record={state.record}
        newSpotId={navState?.newSpotId ?? null}
        selectedSpotId={navState?.selectedSpotId ?? null}
        repeatSighting={navState?.repeatSighting ?? null}
      />
    </>
  );
}
