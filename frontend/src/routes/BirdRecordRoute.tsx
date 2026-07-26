import { useEffect, useState } from 'react';
import { useLocation, useParams } from 'react-router-dom';
import * as api from '../services/api';
import type { BirdRecordDto } from '../services/api';
import { PageMeta } from '../components/PageMeta';
import { BirdRecordPage } from '../pages/BirdRecordPage';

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
  const [state, setState] = useState<LoadState>({ status: 'loading' });

  useEffect(() => {
    let active = true;
    setState({ status: 'loading' });

    // The backend falls back to a colour-ring-code match when a metalRing lookup finds
    // nothing, so the frontend no longer needs to guess which kind of ring this is.
    api
      .lookupBird({ metalRing: ring })
      .then((response) => {
        if (!active) return;
        const bird = response.birds[0];
        if (!bird) {
          setState({ status: 'error', message: 'No bird record found for this ring.' });
          return;
        }
        setState({ status: 'ready', record: bird });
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
  }, [ring]);

  const canonicalPath = `/bird/${encodeURIComponent(ring)}`;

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
  const displayRing = [bird.colourRingColour, bird.colourRingCode].filter(Boolean).join(' ') || bird.metalRing;

  return (
    <>
      <PageMeta
        title={`${displayRing} · ${bird.species ?? 'Gull'} sighting history`}
        description={`Ringing and sighting history for ${displayRing}, a ${bird.species ?? 'gull'} ringed on Flat Holm Island in the Bristol Channel.`}
        path={canonicalPath}
      />
      <BirdRecordPage
        record={state.record}
        newSpotId={navState?.newSpotId ?? null}
        selectedSpotId={navState?.selectedSpotId ?? null}
      />
    </>
  );
}
