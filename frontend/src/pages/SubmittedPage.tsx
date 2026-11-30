import { Link } from 'react-router-dom';
import { DownloadButtons } from '../components/DownloadButtons';
import { PageHeader } from '../components/PageHeader';
import { GullSummary, SharedDetails } from '../components/record/SubmissionDetails';
import { downloadBirdDocuments } from '../services/api';
import type { SubmittedBatch } from '../services/submitted-batch';

const CARD = 'rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)]';

/** What a group of gulls recorded, with the way into each gull's record. */
export function SubmittedPage({ batch, onRecordMore }: { batch: SubmittedBatch; onRecordMore: () => void }) {
  const { birds } = batch;

  return (
    <div>
      <PageHeader
        eyebrow="Public logbook"
        title="Your sightings are saved"
        description={birds.length === 1 ? '1 gull was recorded.' : `${birds.length} gulls were recorded.`}
        actions={
          <button
            type="button"
            onClick={onRecordMore}
            className="cursor-pointer rounded-[11px] border border-rust bg-rust px-5 py-2.5 text-[14px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)]"
          >
            Record more sightings
          </button>
        }
      />

      <div className="grid grid-cols-1 items-start gap-[22px] lg:grid-cols-[2fr_3fr]">
        <section aria-label="Shared details" className={`flex flex-col gap-4 ${CARD}`}>
          <SharedDetails {...batch} />
        </section>

        <section aria-label="Gulls" className={CARD}>
          <div className="mb-4 flex flex-wrap items-center gap-2.5 border-b border-line-3 pb-4">
            <p className="w-full text-[13px] text-slate">
              Download the full record of {birds.length === 1 ? 'this gull' : 'these gulls'}, including earlier
              sightings.
            </p>
            <DownloadButtons
              onDownload={(format) =>
                downloadBirdDocuments(
                  birds.map((bird) => bird.saved.publicId),
                  format,
                )
              }
            />
          </div>
          <ul className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
            {birds.map((bird, index) => (
              <GullSummary key={bird.id} bird={bird} number={index + 1}>
                <Link
                  to={`/bird/${encodeURIComponent(bird.saved.publicId)}`}
                  state={{ newSpotId: bird.saved.spotId }}
                  className="mt-2 inline-block text-[13px] font-semibold text-teal underline"
                >
                  View record{' '}
                  <span className="sr-only">
                    for {bird.colour} {bird.ring.trim()}
                  </span>
                </Link>
              </GullSummary>
            ))}
          </ul>
        </section>
      </div>
    </div>
  );
}
