import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { PageMeta } from '../components/PageMeta';
import { PageHeader } from '../components/PageHeader';
import { NewPasswordFields } from '../components/account/NewPasswordFields';
import { passwordProblem } from '../components/account/password-rules';
import { CARD, ERROR_TEXT, NOTICE, PRIMARY_BUTTON, TEXT_LINK } from '../components/account/styles';
import * as api from '../services/api';

export function SetPasswordPage({ onSignedIn }: { onSignedIn: () => void }) {
  const location = useLocation();
  const navigate = useNavigate();
  // The token travels in the fragment, so it never reaches a server log.
  const [linkToken] = useState(() => new URLSearchParams(location.hash.slice(1)).get('token') ?? '');
  const [password, setPassword] = useState('');
  const [confirmation, setConfirmation] = useState('');
  const [error, setError] = useState('');
  const [deadLink, setDeadLink] = useState(!linkToken);
  const [submitting, setSubmitting] = useState(false);

  // Taken out of the address bar and the history once read.
  useEffect(() => {
    if (location.hash) void navigate({ pathname: location.pathname }, { replace: true });
  }, [location.hash, location.pathname, navigate]);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const problem = passwordProblem(password, confirmation);
    setError(problem);
    if (problem) return;
    setSubmitting(true);
    try {
      await api.setPassword(linkToken, password);
      onSignedIn();
    } catch (err) {
      if (err instanceof api.ApiError && err.code === 'invalid_token') setDeadLink(true);
      else setError(err instanceof Error ? err.message : 'We could not save the password. Please try again.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="mx-auto flex max-w-[440px] flex-col gap-4 pt-6">
      <PageMeta title="Create your password" path="/set-password" noindex />
      <PageHeader eyebrow="Your account" title="Create your password" description="Type it twice to confirm it." align="center" />

      {deadLink ? (
        <div role="alert" className={NOTICE}>
          This link has expired or has already been used.{' '}
          <Link to="/forgot-password" className={TEXT_LINK}>
            Send me a new link
          </Link>
        </div>
      ) : (
        <form noValidate onSubmit={(e) => void submit(e)} className={CARD}>
          <div className="flex flex-col gap-[15px]">
            <NewPasswordFields
              password={password}
              confirmation={confirmation}
              onPasswordChange={setPassword}
              onConfirmationChange={setConfirmation}
            />
            {error && (
              <div role="alert" className={ERROR_TEXT}>
                {error}
              </div>
            )}
            <button type="submit" disabled={submitting} className={PRIMARY_BUTTON}>
              Save password
            </button>
          </div>
        </form>
      )}
    </div>
  );
}
