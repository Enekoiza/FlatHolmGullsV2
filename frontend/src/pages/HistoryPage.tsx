import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { PageHeader } from '../components/PageHeader';
import { PageMeta } from '../components/PageMeta';
import { Skeleton } from '../components/Skeleton';
import { CARD, NOTICE, SECONDARY_BUTTON, TEXT_LINK } from '../components/account/styles';
import * as api from '../services/api';

// The API sends dates ready to show (dd/MM/yyyy), or a dash when the date is not known.
const UNKNOWN_DATE = '—';

export function HistoryPage() {
  const [items, setItems] = useState<api.HistoryItem[] | null>(null);
  const [error, setError] = useState('');
  const [disowning, setDisowning] = useState<api.HistoryItem | null>(null);

  useEffect(() => {
    let active = true;
    api
      .getHistory()
      .then((history) => {
        if (active) setItems(history);
      })
      .catch((e) => {
        if (active) setError(e instanceof Error ? e.message : 'Could not load your history.');
      });
    return () => {
      active = false;
    };
  }, []);

  const disown = async (spotId: number) => {
    await api.disownSighting(spotId);
    setItems((current) => (current ?? []).filter((item) => item.spotId !== spotId));
  };

  return (
    <div className="mx-auto flex max-w-[760px] flex-col gap-4">
      <PageMeta title="History" path="/history" noindex />
      <PageHeader eyebrow="Your account" title="History" description="The sightings you have sent." align="center" />

      {error && (
        <div role="alert" className={NOTICE}>
          {error}
        </div>
      )}
      {!error && items === null && <Skeleton variant="page" />}
      {items?.length === 0 && (
        <div className={`${CARD} text-center text-[14px] text-slate`}>
          No sightings yet.{' '}
          <Link to="/" className={TEXT_LINK}>
            Record one
          </Link>
        </div>
      )}

      {items && items.length > 0 && (
        <ul className="flex flex-col gap-3">
          {items.map((item) => (
            <li key={item.spotId} className={`${CARD} flex flex-wrap items-center justify-between gap-3`}>
              <div className="min-w-0">
                <Link
                  to={`/bird/${encodeURIComponent(item.birdPublicId ?? item.ring)}`}
                  state={{ selectedSpotId: item.spotId }}
                  className="font-mono text-[15px] font-bold text-teal underline"
                >
                  {item.ring}
                </Link>
                <div className="text-[13.5px] text-ink">
                  {item.date}
                  {item.placeName && ` · ${item.placeName}`}
                </div>
                <div className="text-[13px] text-slate">
                  {item.species ?? 'Species not recorded'} · {item.isAlive ? 'Alive' : 'Dead'}
                </div>
                {!item.sentWithAccount && (
                  <div className="mt-1 text-[12.5px] text-[#8a6d2f]">Sent without signing in, using your email.</div>
                )}
              </div>
              {!item.sentWithAccount && (
                <button type="button" onClick={() => setDisowning(item)} className={SECONDARY_BUTTON}>
                  Not mine
                </button>
              )}
            </li>
          ))}
        </ul>
      )}

      {disowning && (
        <ConfirmDialog
          title="Not your sighting?"
          confirmLabel="Remove my email"
          onConfirm={() => disown(disowning.spotId)}
          onClose={() => setDisowning(null)}
        >
          <p className="text-[14px] text-slate">
            Your email will be removed from the sighting of {disowning.ring}
            {disowning.date !== UNKNOWN_DATE && ` on ${disowning.date}`}. The
            sighting itself stays on the site. This cannot be undone.
          </p>
        </ConfirmDialog>
      )}
    </div>
  );
}
