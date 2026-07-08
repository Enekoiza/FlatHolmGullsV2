import { useMemo } from 'react';
import type { Gull } from '../types';
import { distFromHome, fmtDate, speciesDot, statusChipClass } from '../utils';
import { TrackerMap } from '../maps';
import { CheckIcon } from '../components/icons';

interface TrackerPageProps {
  gulls: Gull[];
  activeRing: string;
  selectedId: string | null;
  justAddedId: string | null;
  onSelectGull: (ring: string) => void;
  onSelectSighting: (id: string) => void;
}

export function TrackerPage({
  gulls,
  activeRing,
  selectedId,
  justAddedId,
  onSelectGull,
  onSelectSighting,
}: TrackerPageProps) {
  const gull = gulls.find((g) => g.ring === activeRing) ?? gulls[0];

  const summary = useMemo(() => {
    const furthest = Math.max(0, ...gull.sightings.map((s) => distFromHome(s.lat, s.lon)));
    return {
      ring: gull.ring,
      metal: gull.metal || '—',
      species: gull.species,
      ringed: fmtDate(gull.ringed),
      total: gull.sightings.length,
      furthest: Math.round(furthest).toLocaleString('en-GB'),
    };
  }, [gull]);

  const history = useMemo(
    () => [...gull.sightings].sort((a, b) => b.date.localeCompare(a.date)),
    [gull],
  );

  const dot = speciesDot(gull.species);

  return (
    <div>
      {justAddedId && (
        <div className="animate-fh-rise mb-4 flex items-center gap-2.5 rounded-xl border border-[#b9d7c5] bg-[#e6f0e9] px-4 py-3 text-[14px] text-[#1c6b4a]">
          <CheckIcon />
          <span>Sighting recorded — thank you. It’s highlighted below and awaiting verification.</span>
        </div>
      )}

      {/* Summary bar */}
      <div className="mb-[18px] flex flex-wrap items-end justify-between gap-3.5 rounded-2xl border border-line bg-cream px-[22px] py-5 shadow-[0_5px_20px_rgba(20,38,47,0.06)]">
        <div className="min-w-[240px]">
          <div className="mb-1 text-[11.5px] font-semibold uppercase tracking-[0.14em] text-sand">
            Individual record
          </div>
          <div className="flex flex-wrap items-baseline gap-3">
            <h1 className="m-0 font-serif text-[32px] font-semibold text-ink">{summary.ring}</h1>
            <span className="font-mono text-[13px] text-[#6b7a7d]">{summary.metal}</span>
          </div>
          <div className="mt-[3px] text-[14.5px] text-slate">{summary.species} · Hatched on Flat Holm</div>
        </div>
        <div className="flex flex-wrap gap-[26px]">
          <Stat label="Ringed" value={summary.ringed} />
          <Stat label="Sightings" value={String(summary.total)} />
          <Stat label="Furthest from Flat Holm" value={`${summary.furthest} km`} accent />
        </div>
      </div>

      {/* Gull pills */}
      <div className="mb-4 flex flex-wrap items-center gap-2">
        <span className="mr-0.5 text-[12px] font-semibold uppercase tracking-[0.06em] text-sand">
          Other Flat Holm birds:
        </span>
        {gulls.map((g) => {
          const active = g.ring === activeRing;
          return (
            <button
              key={g.ring}
              onClick={() => onSelectGull(g.ring)}
              className={`cursor-pointer rounded-[20px] border px-3 py-1.5 font-mono text-[12.5px] ${
                active ? 'border-navy-2 bg-navy-2 text-cream-2' : 'border-[#cdbfa2] bg-white text-ink-2'
              }`}
            >
              {g.ring}
            </button>
          );
        })}
      </div>

      {/* Map + history */}
      <div className="flex flex-wrap items-stretch gap-[18px]">
        <div className="min-w-0 flex-[2_1_420px] rounded-2xl border border-navy-edge bg-navy-2 p-3 shadow-[0_6px_22px_rgba(20,38,47,0.12)]">
          <div className="h-[588px] w-full overflow-hidden rounded-[11px]">
            <TrackerMap
              ring={gull.ring}
              sightings={gull.sightings}
              selectedId={selectedId}
              onSelect={onSelectSighting}
            />
          </div>
        </div>

        <div className="flex min-w-0 flex-[1_1_320px] flex-col">
          <div className="mx-0.5 mb-3 mt-0.5 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">
            Sighting history <span className="text-[#a89a7c]">({summary.total})</span>
          </div>
          <div className="flex max-h-[620px] flex-col gap-2.5 overflow-y-auto pr-1">
            {history.map((s) => {
              const selected = s.id === selectedId;
              return (
                <button
                  key={s.id}
                  onClick={() => onSelectSighting(s.id)}
                  className={`block w-full cursor-pointer rounded-xl border p-[13px_15px] text-left transition-all ${
                    selected
                      ? 'border-rust bg-[#fff6f2] shadow-[0_5px_16px_rgba(216,69,42,0.15)]'
                      : 'border-[#e0d3ba] bg-cream shadow-[0_1px_2px_rgba(20,38,47,0.04)]'
                  }`}
                >
                  <div className="mb-[5px] flex items-center gap-2">
                    <span className="h-[9px] w-[9px] flex-none rounded-full" style={{ background: dot }} />
                    <span className="font-mono text-[13.5px] font-medium text-ink">{fmtDate(s.date)}</span>
                    {s.id === justAddedId && (
                      <span className="rounded-[20px] bg-rust px-[7px] py-0.5 text-[10px] font-bold uppercase tracking-[0.06em] text-white">
                        New
                      </span>
                    )}
                    <span
                      className={`ml-auto rounded-[20px] px-2 py-0.5 text-[10.5px] font-semibold uppercase tracking-[0.04em] ${statusChipClass(s.status)}`}
                    >
                      {s.status}
                    </span>
                  </div>
                  <div className="mb-[3px] text-[14.5px] font-medium text-ink-2">{s.location}</div>
                  <div className="flex items-center justify-between">
                    <span className="font-mono text-[12px] text-[#6b7a7d]">
                      {s.lat.toFixed(4)}, {s.lon.toFixed(4)}
                    </span>
                    <span className="text-[11.5px] text-sand">
                      {Math.round(distFromHome(s.lat, s.lon)).toLocaleString('en-GB')} km from colony
                    </span>
                  </div>
                </button>
              );
            })}
          </div>
        </div>
      </div>
    </div>
  );
}

function Stat({ label, value, accent }: { label: string; value: string; accent?: boolean }) {
  return (
    <div>
      <div className="text-[11px] font-semibold uppercase tracking-[0.1em] text-sand">{label}</div>
      <div className={`mt-[3px] font-mono text-[18px] ${accent ? 'text-rust' : 'text-ink'}`}>{value}</div>
    </div>
  );
}
