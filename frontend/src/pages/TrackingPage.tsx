import { useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import * as api from '../services/api';
import type { BirdDetailsDto, BirdRecordDto } from '../services/api';
import { PageMeta } from '../components/PageMeta';
import { RingCodeHint } from '../components/RingCodeHint';
import { ringColourHex } from '../data/ringColours';
import { maskMetalRing } from '../utils';

type Mode = 'colour' | 'metal';

const LABEL = 'mb-1.5 block text-[11.5px] font-bold uppercase tracking-[0.05em] text-slate-2';
const INPUT =
  'w-full rounded-[10px] border border-line-2 bg-white px-[13px] py-[11px] text-[14px] text-ink outline-none focus:border-teal';
const ERROR = 'mt-[5px] text-[12.5px] text-[#c0392b]';

export function TrackingPage() {
  const navigate = useNavigate();
  const [mode, setMode] = useState<Mode>('colour');
  const [value, setValue] = useState('');
  const [error, setError] = useState('');
  const [searching, setSearching] = useState(false);
  const [ringHintOpen, setRingHintOpen] = useState(false);
  const [candidates, setCandidates] = useState<BirdRecordDto[] | null>(null);

  const pick = (next: Mode) => {
    if (next === mode) return; // avoid discarding what's typed on a redundant click
    setMode(next);
    setValue('');
    setError('');
    setCandidates(null);
  };

  const search = async (e: FormEvent) => {
    e.preventDefault();
    const code = value.trim();
    if (!code) {
      setError(mode === 'colour' ? 'Enter a colour ring code.' : 'Enter a metal ring code.');
      return;
    }
    setSearching(true);
    setError('');
    setCandidates(null);
    try {
      // Validate the ring exists before routing, so a typo stays on the form
      // with a helpful message instead of landing on an empty bird page.
      const response = await api.lookupBird(
        mode === 'colour' ? { colourRingCode: code } : { metalRing: code },
      );
      if (response.birds.length === 0) {
        setError('No bird found for that ring.');
        return;
      }
      if (response.birds.length > 1) {
        // A colour ring code can be reused across birds once the earlier one is retired/dead —
        // each has a unique metal ring, so let the visitor pick which one they meant instead of
        // silently guessing.
        setCandidates(response.birds);
        return;
      }
      // Route to the shareable, deep-linkable record page. /bird/:ring loads the
      // bird from the URL alone, so the link can be copied and sent to anyone.
      navigate(`/bird/${encodeURIComponent(code)}`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Search failed. Please try again.');
    } finally {
      setSearching(false);
    }
  };

  return (
    <div>
      <PageMeta
        title="Track a ring"
        description="Look up a colour-ringed or metal-ringed Lesser Black-backed Gull from Flat Holm Island and see its full sighting history."
        path="/tracking"
      />
      <div className="mb-5">
        <div className="mb-1.5 text-[12px] font-semibold uppercase tracking-[0.16em] text-eyebrow">
          Ring tracker
        </div>
        <h1 className="m-0 font-serif text-[34px] font-semibold text-ink">Tracking</h1>
        <p className="mt-2 max-w-[640px] text-[15px] text-slate">
          Look up a ringed bird and its full sighting history. Search by either its colour ring
          code or its metal ring code — one or the other.
        </p>
      </div>

      <form
        onSubmit={search}
        className="mb-6 rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)]"
      >
        <div className="mb-4 inline-flex rounded-[10px] border border-line-2 bg-white p-1">
          <button
            type="button"
            onClick={() => pick('colour')}
            className={`cursor-pointer rounded-[7px] px-4 py-2 text-[13px] font-semibold ${
              mode === 'colour' ? 'bg-teal text-white' : 'text-slate-2'
            }`}
          >
            Colour ring code
          </button>
          <button
            type="button"
            onClick={() => pick('metal')}
            className={`cursor-pointer rounded-[7px] px-4 py-2 text-[13px] font-semibold ${
              mode === 'metal' ? 'bg-teal text-white' : 'text-slate-2'
            }`}
          >
            Metal ring code
          </button>
        </div>

        <div className="flex flex-wrap items-end gap-3">
          <div className="relative min-w-[240px] flex-1">
            <label className={LABEL}>
              {mode === 'colour' ? 'Colour ring code' : 'Metal ring code'}
            </label>
            {mode === 'colour' && <RingCodeHint open={ringHintOpen} />}
            <input
              value={value}
              onChange={(e) => {
                setValue(e.target.value.toUpperCase());
                if (error) setError('');
                if (candidates) setCandidates(null);
              }}
              onFocus={() => {
                if (mode === 'colour') setRingHintOpen(true);
              }}
              onBlur={() => setRingHintOpen(false)}
              placeholder={mode === 'colour' ? 'e.g. F:J64, F:654 or 6JK' : 'e.g. GBT·FH12345'}
              className={`${INPUT} font-mono`}
            />
          </div>
          <button
            type="submit"
            disabled={searching}
            className="cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)] disabled:cursor-not-allowed disabled:opacity-60"
          >
            {searching ? 'Searching…' : 'Track'}
          </button>
        </div>
        {error && <div className={ERROR}>{error}</div>}
      </form>

      {candidates && (
        <CandidatePicker
          candidates={candidates}
          onPick={(bird) => {
            // Every candidate reaching this picker has a colour ring code (LookupBirdQueryHandler
            // only ever returns multiple candidates from its colour-ring match branch — even a
            // metal-ring-mode search that finds nothing retries as a colour-ring search, since a
            // bare colour code looks just like a metal ring). Routing on that instead of the
            // metal ring, matching the backend's own bird-link convention (see
            // SubmitSightingCommandHandler.BuildBirdLink), keeps the full metal ring out of the
            // URL bar/browser history/shareable link for a bird the visitor only searched for by
            // colour.
            //
            // But (code, colour) alone doesn't uniquely resolve back to THIS bird: it's exactly
            // what LookupBirdQueryHandler matches on, and it can legitimately return more than
            // one row (that's the reused-colour-ring scenario this picker exists to disambiguate
            // in the first place — BirdRecordRoute's own re-resolution would otherwise silently
            // fall back to "most recently ringed", which may not be the one just picked). The
            // metal ring is passed via router state — never the URL — so a fresh, un-ambiguous
            // load of the exact same link (no state) still degrades to that same "most recent"
            // fallback rather than erroring, while a same-session click lands on the right bird.
            const path = bird.colourRingCode
              ? `/bird/${encodeURIComponent(bird.colourRingCode)}`
              : `/bird/${encodeURIComponent(bird.metalRing)}`;
            const query = bird.colourRingCode && bird.colourRingColour
              ? `?colour=${encodeURIComponent(bird.colourRingColour)}`
              : '';
            navigate(`${path}${query}`, { state: { metalRing: bird.metalRing } });
          }}
        />
      )}
    </div>
  );
}

function CandidatePicker({
  candidates,
  onPick,
}: {
  candidates: BirdRecordDto[];
  onPick: (bird: BirdDetailsDto) => void;
}) {
  return (
    <div className="rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)]">
      <div className="mb-1 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">
        Multiple gulls match that ring
      </div>
      <p className="m-0 mb-4 text-[13px] text-sand">
        This colour ring code has been used for more than one bird. Pick the one you mean.
      </p>
      <div className="flex flex-col gap-2.5">
        {candidates.map(({ bird }) => (
          <button
            key={bird.metalRing}
            type="button"
            onClick={() => onPick(bird)}
            className="flex cursor-pointer flex-wrap items-center gap-3 rounded-xl border border-[#e0d3ba] bg-white px-4 py-3 text-left transition-colors hover:border-teal"
          >
            <span
              className="h-3.5 w-3.5 flex-none rounded-full border border-black/15"
              style={{ background: ringColourHex(bird.colourRingColour ?? '') }}
            />
            <span className="font-mono text-[13.5px] font-medium text-ink">
              {[bird.colourRingColour, bird.colourRingCode].filter(Boolean).join(' ') || bird.metalRing}
            </span>
            <span
              className={`rounded-[20px] px-2 py-[2px] text-[10.5px] font-bold uppercase tracking-[0.04em] ${
                bird.alive ? 'bg-[#e2f0e8] text-[#1c6b4a]' : 'bg-[#f7ded7] text-[#b8371f]'
              }`}
            >
              {bird.alive ? 'Alive' : 'Dead'}
            </span>
            <span className="text-[13px] text-slate">{bird.species ?? 'Unknown species'}</span>
            <span className="ml-auto flex items-center gap-3 text-[12px] text-sand">
              <span className="font-mono">{maskMetalRing(bird.metalRing)}</span>
              <span>Ringed {bird.ringedDateDisplay ?? '—'}</span>
            </span>
          </button>
        ))}
      </div>
    </div>
  );
}
