import { useId } from 'react';
import type { ComponentProps } from 'react';
import { DM_INPUT, DM_LABEL } from '../form-styles';

export function Field({ label, ...input }: { label: string } & ComponentProps<'input'>) {
  const id = useId();

  return (
    <div>
      <label htmlFor={id} className={DM_LABEL}>
        {label}
      </label>
      <input
        id={id}
        className={`${DM_INPUT} disabled:cursor-not-allowed disabled:bg-line disabled:text-slate`}
        {...input}
      />
    </div>
  );
}
