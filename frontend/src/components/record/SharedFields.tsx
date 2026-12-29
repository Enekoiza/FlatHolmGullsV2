import { useId } from 'react';
import { Link } from 'react-router-dom';
import type { SightingDetails } from '../../types';
import { todayIso } from '../../utils';
import { Switch } from '../Switch';
import { ERROR, INPUT, LABEL, LOCKED } from './styles';

export function DateField({
  value,
  error,
  disabled,
  onChange,
}: {
  value: string;
  error?: string;
  disabled?: boolean;
  onChange: (value: string) => void;
}) {
  const id = useId();

  return (
    <div>
      <label htmlFor={id} className={LABEL}>
        Date seen <span className="text-rust">*</span>
      </label>
      <input
        id={id}
        type="date"
        value={value}
        onChange={(e) => onChange(e.target.value)}
        max={todayIso()}
        disabled={disabled}
        className={`${INPUT} py-2.5 ${LOCKED}`}
      />
      {error && <div className={ERROR}>{error}</div>}
    </div>
  );
}

export interface ReporterAccount {
  firstName: string;
  surname: string;
  email: string;
}

/** Who is reporting, and what they want done with those details. */
export function ObserverFields({
  details,
  onChange,
  rememberDetails,
  onToggleRememberDetails,
  severalGulls,
  disabled,
  account,
}: {
  details: SightingDetails;
  onChange: (change: Partial<SightingDetails>) => void;
  rememberDetails: boolean;
  onToggleRememberDetails: () => void;
  severalGulls: boolean;
  /** Locks what is sent with the sightings; remembering it on this device stays available. */
  disabled?: boolean;
  /** When signed in, who is reporting is already known and is not asked for. */
  account?: ReporterAccount | null;
}) {
  const nameId = useId();
  const emailId = useId();
  const rememberId = useId();
  const email = (account?.email ?? details.email).trim();

  return (
    <>
      {account ? (
        <p className="rounded-[10px] border border-line-2 bg-cream-3 px-3.5 py-3 text-[13px] text-slate">
          Recording as <strong className="text-ink">{`${account.firstName} ${account.surname}`}</strong> ({account.email}
          ).
        </p>
      ) : (
        <>
          <div className="grid grid-cols-1 gap-[13px] sm:grid-cols-2">
            <div>
              <label htmlFor={nameId} className={LABEL}>
                Observer name
              </label>
              <input
                id={nameId}
                value={details.observer}
                onChange={(e) => onChange({ observer: e.target.value })}
                placeholder="Your name"
                maxLength={255}
                disabled={disabled}
                className={`${INPUT} ${LOCKED}`}
              />
            </div>
            <div>
              <label htmlFor={emailId} className={LABEL}>
                Email
              </label>
              <input
                id={emailId}
                type="email"
                value={details.email}
                onChange={(e) => {
                  const value = e.target.value;
                  onChange(value.trim() === '' ? { email: value, notifyOnFutureSightings: false } : { email: value });
                }}
                placeholder="you@example.com"
                maxLength={255}
                disabled={disabled}
                className={`${INPUT} ${LOCKED}`}
              />
            </div>
          </div>

          <div className="flex items-start gap-3 text-[13px] text-slate">
            <Switch checked={rememberDetails} onChange={onToggleRememberDetails} aria-labelledby={rememberId} />
            <span>
              <span id={rememberId}>
                Remember my name and email on this device. Remembering them doesn&apos;t send them anywhere.
              </span>{' '}
              <Link to="/privacy" className="font-semibold text-teal underline">
                Privacy
              </Link>
            </span>
          </div>
        </>
      )}

      {email !== '' && (
        <label className="flex cursor-pointer items-start gap-2.5 rounded-[10px] border border-line-2 bg-cream-3 px-3.5 py-3 text-[13px] text-slate">
          <input
            type="checkbox"
            checked={details.notifyOnFutureSightings}
            onChange={(e) => onChange({ notifyOnFutureSightings: e.target.checked })}
            disabled={disabled}
            className="mt-0.5 h-4 w-4 flex-none cursor-pointer accent-rust disabled:cursor-not-allowed"
          />
          <span>
            Email me at <strong className="text-ink">{email}</strong> whenever someone else reports a new sighting of{' '}
            {severalGulls ? 'any of these gulls' : 'this gull'}.
          </span>
        </label>
      )}
    </>
  );
}
