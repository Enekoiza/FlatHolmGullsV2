import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { PageMeta } from '../components/PageMeta';
import { PageHeader } from '../components/PageHeader';
import { Field } from '../components/account/Field';
import { CARD, ERROR_TEXT, NOTICE, PRIMARY_BUTTON, TEXT_LINK } from '../components/account/styles';
import { ApiError } from '../services/api';

export function LoginPage({
  onLogin,
  sessionExpired = false,
}: {
  onLogin: (username: string, password: string, keepSignedIn: boolean) => Promise<void>;
  sessionExpired?: boolean;
}) {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [keepSignedIn, setKeepSignedIn] = useState(false);
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (!username.trim() || !password) {
      setError('Enter your email or username and your password.');
      return;
    }
    setError('');
    setSubmitting(true);
    try {
      await onLogin(username.trim(), password, keepSignedIn);
    } catch (err) {
      if (err instanceof ApiError && err.code === 'account_banned') {
        setError('This account has been blocked. You can still record sightings without signing in.');
      } else {
        setError(err instanceof Error ? err.message : 'Sign in failed. Please try again.');
      }
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="mx-auto flex max-w-[440px] flex-col gap-4 pt-6">
      <PageMeta title="Sign in" path="/login" noindex />
      <PageHeader eyebrow="Your account" title="Sign in" description="See your history and record sightings faster." align="center" />

      {sessionExpired && <div className={NOTICE}>Your session has expired. Please log in again.</div>}

      <form noValidate onSubmit={(e) => void submit(e)} className={CARD}>
        <div className="flex flex-col gap-[15px]">
          <Field
            label="Email or username"
            autoComplete="username"
            value={username}
            onChange={(e) => {
              setUsername(e.target.value);
              setError('');
            }}
          />
          <Field
            label="Password"
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => {
              setPassword(e.target.value);
              setError('');
            }}
          />
          <label className="flex items-center gap-2 text-[13.5px] text-ink">
            <input type="checkbox" checked={keepSignedIn} onChange={(e) => setKeepSignedIn(e.target.checked)} />
            Keep me signed in
          </label>

          {error && (
            <div role="alert" className={ERROR_TEXT}>
              {error}
            </div>
          )}

          <button type="submit" disabled={submitting} className={PRIMARY_BUTTON}>
            {submitting ? 'Signing in…' : 'Log in'}
          </button>
          <div className="flex flex-wrap justify-between gap-2 text-[13px]">
            <Link to="/forgot-password" className={TEXT_LINK}>
              Forgotten your password?
            </Link>
            <Link to="/register" className={TEXT_LINK}>
              Create an account
            </Link>
          </div>
        </div>
      </form>
    </div>
  );
}
