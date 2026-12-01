import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import * as api from '../services/api';
import type { StatisticsResult } from '../services/api';
import { PageMeta } from '../components/PageMeta';
import { PageHeader } from '../components/PageHeader';
import { Skeleton } from '../components/Skeleton';

const CARD =
  'rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)]';
const CARD_TITLE = 'mb-1 font-serif text-[20px] font-semibold text-ink';
const CARD_SUBTITLE = 'mb-5 text-[13.5px] text-slate';
const EMPTY = 'py-10 text-center text-[13.5px] text-slate';

const COLOR_RUST = '#d8452a';
const COLOR_TEAL = '#2f7d8f';
const COLOR_TEAL_DEEP = '#1a5566';
const COLOR_LINE = '#ddd0b6';

const COUNTRY_PALETTE = [COLOR_TEAL, COLOR_TEAL_DEEP, COLOR_RUST, '#8a7a5c', '#5b6b6e'];

// A colour ring code alone can be reused across birds of different colours (e.g. "Red 1ZF" and
// "Green 1ZF") — the colour disambiguates which bird this bar/link means, so /bird/:ring doesn't
// silently fall back to "most recently ringed" and land on the wrong one.
function birdLink(colourRingCode: string, colourRingColour?: string): string {
  return colourRingColour
    ? `/bird/${encodeURIComponent(colourRingCode)}?colour=${encodeURIComponent(colourRingColour)}`
    : `/bird/${encodeURIComponent(colourRingCode)}`;
}

type LoadState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'ready'; data: StatisticsResult };

function tooltipStyle() {
  return {
    background: '#fffdf8',
    border: `1px solid ${COLOR_LINE}`,
    borderRadius: 8,
    fontSize: 13,
  };
}

export function StatisticsPage() {
  const [state, setState] = useState<LoadState>({ status: 'loading' });

  useEffect(() => {
    let active = true;
    api
      .getStatistics()
      .then((data) => {
        if (active) setState({ status: 'ready', data });
      })
      .catch((err) => {
        if (active) {
          setState({
            status: 'error',
            message: err instanceof Error ? err.message : 'Could not load statistics.',
          });
        }
      });
    return () => {
      active = false;
    };
  }, []);

  return (
    <div>
      <PageMeta
        title="Statistics"
        description="Sightings, visitor origins and the oldest living gulls tracked on Flat Holm Island."
        path="/statistics"
      />
      <PageHeader
        eyebrow="Statistics"
        title="Project statistics"
        description="A look at the numbers behind the ringing project: how many sightings come in each year, where our reporters are visiting from, and the oldest gulls still being seen."
      />

      {state.status === 'loading' && <Skeleton variant="cards" label="Loading statistics…" />}
      {state.status === 'error' && (
        <div className={`${EMPTY} text-[#c0392b]`}>{state.message}</div>
      )}

      {state.status === 'ready' && (
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
          <section className={CARD}>
            <h2 className={CARD_TITLE}>Sightings by year</h2>
            <p className={CARD_SUBTITLE}>Number of sighting reports submitted each year.</p>
            {state.data.sightingsByYear.length === 0 ? (
              <div className={EMPTY}>No sightings recorded yet.</div>
            ) : (
              <ResponsiveContainer width="100%" height={280}>
                <BarChart data={state.data.sightingsByYear} margin={{ top: 4, right: 8, left: -12, bottom: 4 }}>
                  <CartesianGrid stroke={COLOR_LINE} vertical={false} />
                  <XAxis dataKey="year" tick={{ fontSize: 12, fill: '#5b6b6e' }} axisLine={{ stroke: COLOR_LINE }} tickLine={false} />
                  <YAxis allowDecimals={false} tick={{ fontSize: 12, fill: '#5b6b6e' }} axisLine={false} tickLine={false} />
                  <Tooltip contentStyle={tooltipStyle()} cursor={{ fill: 'rgba(47,125,143,0.08)' }} />
                  <Bar dataKey="sightings" name="Sightings" fill={COLOR_TEAL} radius={[6, 6, 0, 0]} />
                </BarChart>
              </ResponsiveContainer>
            )}
          </section>

          <section className={CARD}>
            <h2 className={CARD_TITLE}>Where our reporters come from</h2>
            <p className={CARD_SUBTITLE}>
              Countries of visitors who have submitted a sighting, by IP-derived location.
            </p>
            {state.data.visitorCountries.length === 0 ? (
              <div className={EMPTY}>No submissions recorded yet.</div>
            ) : (
              <ResponsiveContainer width="100%" height={Math.max(280, state.data.visitorCountries.length * 34)}>
                <BarChart
                  data={state.data.visitorCountries}
                  layout="vertical"
                  margin={{ top: 4, right: 24, left: 8, bottom: 4 }}
                >
                  <CartesianGrid stroke={COLOR_LINE} horizontal={false} />
                  <XAxis type="number" allowDecimals={false} tick={{ fontSize: 12, fill: '#5b6b6e' }} axisLine={{ stroke: COLOR_LINE }} tickLine={false} />
                  <YAxis
                    type="category"
                    dataKey="country"
                    width={110}
                    tick={{ fontSize: 12, fill: '#5b6b6e' }}
                    axisLine={false}
                    tickLine={false}
                  />
                  <Tooltip contentStyle={tooltipStyle()} cursor={{ fill: 'rgba(47,125,143,0.08)' }} />
                  <Bar dataKey="visitors" name="Reporters" radius={[0, 6, 6, 0]}>
                    {state.data.visitorCountries.map((entry, index) => (
                      <Cell key={entry.country} fill={COUNTRY_PALETTE[index % COUNTRY_PALETTE.length]} />
                    ))}
                  </Bar>
                </BarChart>
              </ResponsiveContainer>
            )}
          </section>

          <section className={`${CARD} lg:col-span-2`}>
            <h2 className={CARD_TITLE}>Oldest gulls still flying</h2>
            <p className={CARD_SUBTITLE}>
              Longest confirmed span between ringing and the most recent sighting. Click a bar to see its full record.
            </p>
            {state.data.oldestLivingBirds.length === 0 ? (
              <div className={EMPTY}>No living, ringed birds on record yet.</div>
            ) : (
              <ResponsiveContainer width="100%" height={Math.max(280, state.data.oldestLivingBirds.length * 34)}>
                <BarChart
                  data={state.data.oldestLivingBirds}
                  layout="vertical"
                  margin={{ top: 4, right: 24, left: 8, bottom: 4 }}
                >
                  <CartesianGrid stroke={COLOR_LINE} horizontal={false} />
                  <XAxis
                    type="number"
                    allowDecimals={false}
                    tick={{ fontSize: 12, fill: '#5b6b6e' }}
                    axisLine={{ stroke: COLOR_LINE }}
                    tickLine={false}
                    label={{ value: 'Years between ring and last seen', position: 'insideBottom', offset: -2, fontSize: 12, fill: '#5b6b6e' }}
                  />
                  <YAxis
                    type="category"
                    dataKey="colourRingCode"
                    width={64}
                    tick={{ fontSize: 12, fill: '#5b6b6e', fontFamily: 'IBM Plex Mono, ui-monospace, monospace' }}
                    axisLine={false}
                    tickLine={false}
                  />
                  <Tooltip
                    contentStyle={tooltipStyle()}
                    cursor={{ fill: 'rgba(216,69,42,0.08)' }}
                    formatter={(value) => [value, 'Years between ring and last seen']}
                    labelFormatter={(label, payload) => {
                      const entry = payload?.[0]?.payload as { ring?: string; ringedYear?: number } | undefined;
                      const displayLabel = entry?.ring ?? label;
                      return entry?.ringedYear ? (
                        <>
                          {displayLabel} · ringed {entry.ringedYear}
                        </>
                      ) : (
                        displayLabel
                      );
                    }}
                  />
                  <Bar
                    dataKey="yearsSinceRinging"
                    name="Years since ringing"
                    fill={COLOR_RUST}
                    radius={[0, 6, 6, 0]}
                    cursor="pointer"
                    onClick={(data) => {
                      const bird = data as { colourRingCode?: string; colourRingColour?: string };
                      if (bird.colourRingCode) window.location.assign(birdLink(bird.colourRingCode, bird.colourRingColour));
                    }}
                  />
                </BarChart>
              </ResponsiveContainer>
            )}
            {state.data.oldestLivingBirds.length > 0 && (
              <ul className="mt-4 flex flex-wrap gap-x-5 gap-y-1.5 text-[12.5px] text-slate">
                {state.data.oldestLivingBirds.map((bird) => (
                  <li key={`${bird.colourRingColour}-${bird.colourRingCode}`}>
                    <Link to={birdLink(bird.colourRingCode, bird.colourRingColour)} className="font-mono text-teal-deep hover:underline">
                      {bird.colourRingCode}
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </section>
        </div>
      )}
    </div>
  );
}
