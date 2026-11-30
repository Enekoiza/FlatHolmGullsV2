import { useId } from 'react';
import type { BirdErrors } from '../../services/record-validation';
import { ConditionField, NotesField, RingCodeField, RingColourField, SpeciesField } from './BirdFields';
import { PhotoPicker } from './PhotoPicker';
import { MAX_BIRDS } from './record-form';
import type { BirdDraft, BirdUpdate } from './record-form';

interface BirdHandlers {
  onEdit: (id: number, change: Partial<BirdDraft>) => void;
  onUpdate: (id: number, change: Parameters<BirdUpdate>[0]) => void;
  onRemove: (id: number) => void;
  onProcessingChange: (processing: boolean) => void;
}

function BirdCard({
  bird,
  number,
  colours,
  errors,
  removable,
  processing,
  onEdit,
  onUpdate,
  onRemove,
  onProcessingChange,
}: BirdHandlers & {
  bird: BirdDraft;
  number: number;
  colours: string[];
  errors: BirdErrors;
  removable: boolean;
  processing: boolean;
}) {
  const titleId = useId();
  const edit = (change: Partial<BirdDraft>) => onEdit(bird.id, change);
  const failed = bird.failure !== undefined || Object.keys(errors).length > 0;

  return (
    <div
      role="group"
      aria-labelledby={titleId}
      data-state={failed ? 'failed' : undefined}
      className={`flex flex-col gap-[15px] rounded-xl bg-white/60 p-4 ${
        failed ? 'border-2 border-[#b8371f]' : 'border border-line-2'
      }`}
    >
      <div className="flex items-center gap-3">
        <h3 id={titleId} className="mr-auto text-[14px] font-bold text-ink">
          Gull {number}
        </h3>
        {failed && (
          <span className="rounded-full bg-[#b8371f] px-2.5 py-0.5 text-[12px] font-semibold text-white">Not saved</span>
        )}
        {removable && (
          <button
            type="button"
            onClick={() => onRemove(bird.id)}
            disabled={processing}
            aria-label={`Remove gull ${number}`}
            className="cursor-pointer text-[12.5px] font-semibold text-rust disabled:cursor-not-allowed disabled:opacity-60"
          >
            Remove
          </button>
        )}
      </div>

      {bird.failure && (
        <div
          role="alert"
          className="rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]"
        >
          {bird.failure.message}
          {bird.failure.code === 'idempotency_key_reused' && (
            <div className="mt-2 flex flex-col items-start gap-2">
              <span>Your earlier attempt was saved. Saving again will create a second record.</span>
              <button
                type="button"
                onClick={() => edit({ submissionId: undefined, failure: undefined })}
                className="cursor-pointer rounded-[8px] border border-[#9c3a24] bg-white px-3 py-1.5 font-semibold"
              >
                Save as a new sighting
              </button>
            </div>
          )}
        </div>
      )}

      <div className="grid grid-cols-1 gap-[13px] sm:grid-cols-2">
        <RingCodeField value={bird.ring} error={errors.ring} onChange={(ring) => edit({ ring })} />
        <RingColourField
          value={bird.colour}
          colours={colours}
          error={errors.colour}
          onChange={(colour) => edit({ colour })}
        />
      </div>
      <SpeciesField value={bird.species} onChange={(species) => edit({ species })} />
      <ConditionField value={bird.status} onChange={(status) => edit({ status })} />
      <NotesField value={bird.notes} onChange={(notes) => edit({ notes })} />
      <PhotoPicker
        bird={bird}
        onUpdate={(change) => onUpdate(bird.id, change)}
        onProcessingChange={onProcessingChange}
      />
    </div>
  );
}

/** A gull already recorded: only what is needed to recognise it and open its record. */
function SavedBirdCard({ bird, number }: { bird: BirdDraft & { saved: NonNullable<BirdDraft['saved']> }; number: number }) {
  const titleId = useId();

  return (
    <div
      role="group"
      aria-labelledby={titleId}
      data-state="saved"
      className="flex flex-col gap-1.5 rounded-xl border-2 border-[#1c6b4a] bg-[#e8f5ee] px-4 py-3"
    >
      <div className="flex items-center gap-3">
        <h3 id={titleId} className="mr-auto text-[14px] font-bold text-ink">
          Gull {number}
        </h3>
        <span className="rounded-full bg-[#1c6b4a] px-2.5 py-0.5 text-[12px] font-semibold text-white">Saved</span>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-2 text-[13px]">
        <span className="text-slate">
          <span className="font-mono font-bold text-ink">
            {bird.colour} {bird.ring.trim()}
          </span>{' '}
          · {bird.species}
        </span>
        {/* A new tab, so the gulls still waiting to be corrected are not lost. */}
        <a
          href={`/bird/${encodeURIComponent(bird.saved.publicId)}`}
          target="_blank"
          rel="noreferrer"
          className="font-semibold text-[#1c6b4a] underline"
        >
          View record{' '}
          <span className="sr-only">
            for {bird.colour} {bird.ring.trim()} (opens in a new tab)
          </span>
        </a>
      </div>
    </div>
  );
}

export function BirdList({
  birds,
  colours,
  errors,
  processing,
  onAdd,
  ...handlers
}: BirdHandlers & {
  birds: BirdDraft[];
  colours: string[];
  errors: Record<number, BirdErrors>;
  processing: boolean;
  onAdd: () => void;
}) {
  return (
    <>
      {birds.map((bird, index) =>
        bird.saved ? (
          <SavedBirdCard key={bird.id} bird={{ ...bird, saved: bird.saved }} number={index + 1} />
        ) : (
          <BirdCard
            key={bird.id}
            bird={bird}
            number={index + 1}
            colours={colours}
            errors={errors[bird.id] ?? {}}
            removable={birds.length > 1}
            processing={processing}
            {...handlers}
          />
        ),
      )}
      <button
        type="button"
        onClick={onAdd}
        disabled={birds.length >= MAX_BIRDS}
        className="cursor-pointer self-start rounded-[10px] border border-teal bg-white px-4 py-2 text-[13.5px] font-semibold text-teal disabled:cursor-not-allowed disabled:opacity-60"
      >
        Add another gull
      </button>
    </>
  );
}
