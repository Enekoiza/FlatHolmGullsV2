import { useState } from 'react';
import type { FormEvent } from 'react';
import { PageMeta } from '../components/PageMeta';

const LABEL = 'mb-1.5 block text-[11.5px] font-bold uppercase tracking-[0.05em] text-slate-2';
const INPUT =
  'w-full rounded-[10px] border border-line-2 bg-white px-[13px] py-[11px] text-[14px] text-ink outline-none focus:border-teal';
const ERROR = 'mt-[5px] text-[12.5px] text-[#c0392b]';

export function LoginPage({
  onLogin,
  sessionExpired = false,
}: {
  onLogin: (username: string, password: string) => Promise<void>;
  sessionExpired?: boolean;
}) {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (!username.trim() || !password) {
      setError('Enter your username and password to sign in.');
      return;
    }
    setError('');
    setSubmitting(true);
    try {
      await onLogin(username.trim(), password);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Sign in failed. Please try again.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="mx-auto flex max-w-[440px] flex-col pt-6">
      <PageMeta title="Admin sign in" path="/login" noindex />
      <div className="mb-5 text-center">
        <div className="mb-1.5 text-[12px] font-semibold uppercase tracking-[0.16em] text-[#7a6a4c]">
          Restricted area
        </div>
        <h1 className="m-0 font-serif text-[34px] font-semibold text-ink">Admin sign in</h1>
        <p className="mt-2 text-[15px] text-slate">
          Sign in to manage sightings, verify records and export data.
        </p>
      </div>

      {sessionExpired && (
        <div className="mb-4 rounded-xl border border-[#e6cfa8] bg-[#fbf1dc] px-4 py-3 text-center text-[13.5px] text-[#8a6d2f]">
          Your session has expired. Please log in again.
        </div>
      )}

      <form
        onSubmit={submit}
        className="rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)]"
      >
        <div className="flex flex-col gap-[15px]">
          <div>
            <label className={LABEL}>
              Username <span className="text-rust">*</span>
            </label>
            <input
              value={username}
              onChange={(e) => {
                setUsername(e.target.value);
                if (error) setError('');
              }}
              placeholder="Your username"
              autoComplete="username"
              className={INPUT}
            />
          </div>

          <div>
            <label className={LABEL}>
              Password <span className="text-rust">*</span>
            </label>
            <input
              type="password"
              value={password}
              onChange={(e) => {
                setPassword(e.target.value);
                if (error) setError('');
              }}
              placeholder="••••••••"
              autoComplete="current-password"
              className={INPUT}
            />
          </div>

          {error && <div className={ERROR}>{error}</div>}

          <button
            type="submit"
            disabled={submitting}
            className="mt-1 cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)] disabled:cursor-not-allowed disabled:opacity-60"
          >
            {submitting ? 'Signing in…' : 'Log in'}
          </button>
        </div>
      </form>
    </div>
  );
}
