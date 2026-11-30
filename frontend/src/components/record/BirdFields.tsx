import { useId, useState } from 'react';
import type { LifeStatus, Species } from '../../types';
import { RingCodeHint } from '../RingCodeHint';
import { ERROR, INPUT, LABEL, MONO_INPUT } from './styles';

export function RingCodeField({
  value,
  error,
  onChange,
}: {
  value: string;
  error?: string;
  onChange: (value: string) => void;
}) {
  const id = useId();
  const [hintOpen, setHintOpen] = useState(false);

  return (
    <div className="relative">
      <label htmlFor={id} className={LABEL}>
        Colour ring code <span className="text-rust">*</span>
      </label>
      <RingCodeHint open={hintOpen} />
      <input
        id={id}
        value={value}
        onChange={(e) => onChange(e.target.value.toUpperCase())}
        onFocus={() => setHintOpen(true)}
        onBlur={() => setHintOpen(false)}
        placeholder="e.g. F:J64, F:654 or 6JK"
        className={`${MONO_INPUT} text-[14.5px] ${error ? '!border-[#c0392b] focus:!border-[#c0392b]' : ''}`}
      />
      {error && <div className={ERROR}>{error}</div>}
    </div>
  );
}

export function SpeciesField({ value, onChange }: { value: Species; onChange: (value: Species) => void }) {
  const id = useId();

  return (
    <div>
      <label htmlFor={id} className={LABEL}>
        Species
      </label>
      {/* Deliberately only these two — Great Black-backed Gull is a supported Species value
          elsewhere (types, API, dot colours) but isn't offered here on the public form yet. */}
      <select id={id} value={value} onChange={(e) => onChange(e.target.value as Species)} className={INPUT}>
        <option>Lesser Black-backed Gull</option>
        <option>Herring Gull</option>
      </select>
    </div>
  );
}

export function RingColourField({
  value,
  colours,
  error,
  onChange,
}: {
  value: string;
  colours: string[];
  error?: string;
  onChange: (value: string) => void;
}) {
  const id = useId();

  return (
    <div>
      <label htmlFor={id} className={LABEL}>
        Ring colour <span className="text-rust">*</span>
      </label>
      <select id={id} value={value} onChange={(e) => onChange(e.target.value)} className={INPUT}>
        {colours.map((c) => (
          <option key={c} value={c}>
            {c}
          </option>
        ))}
      </select>
      {error && <div className={ERROR}>{error}</div>}
    </div>
  );
}

export function ConditionField({ value, onChange }: { value: LifeStatus; onChange: (value: LifeStatus) => void }) {
  return (
    <div>
      <span className={LABEL}>Bird condition</span>
      <div className="inline-flex rounded-[10px] border border-line-2 bg-white p-1">
        {(['Alive', 'Dead'] as const).map((s) => {
          const active = value === s;
          const activeClass =
            s === 'Alive' ? 'bg-[#1c6b4a] text-white shadow-sm' : 'bg-[#b8371f] text-white shadow-sm';
          return (
            <button
              key={s}
              type="button"
              onClick={() => onChange(s)}
              aria-pressed={active}
              className={`cursor-pointer rounded-[7px] px-5 py-2 text-[13.5px] font-semibold transition-colors ${
                active ? activeClass : 'text-slate'
              }`}
            >
              {s}
            </button>
          );
        })}
      </div>
    </div>
  );
}

export function NotesField({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const id = useId();

  return (
    <div>
      <label htmlFor={id} className={LABEL}>
        Condition / behaviour notes
      </label>
      <textarea
        id={id}
        value={value}
        onChange={(e) => onChange(e.target.value)}
        rows={3}
        maxLength={2000}
        placeholder="Plumage, behaviour, company, any injuries…"
        className={`${INPUT} resize-y`}
      />
    </div>
  );
}
