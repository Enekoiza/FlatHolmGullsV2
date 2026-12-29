import { useState } from 'react';
import type { FormEvent } from 'react';
import { PageMeta } from '../components/PageMeta';
import { PageHeader } from '../components/PageHeader';
import { Field } from '../components/account/Field';
import { CARD, ERROR_TEXT, NOTICE, PRIMARY_BUTTON } from '../components/account/styles';
import * as api from '../services/api';

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('');
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [sent, setSent] = useState(false);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (!email.trim()) {
      setError('Enter your email.');
      return;
    }
    setError('');
    setSubmitting(true);
    try {
      await api.forgotPassword(email.trim());
      setSent(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'We could not send the link. Please try again.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="mx-auto flex max-w-[440px] flex-col gap-4 pt-6">
      <PageMeta title="Forgotten password" path="/forgot-password" noindex />
      <PageHeader
        eyebrow="Your account"
        title="Forgotten password"
        description="We will email you a link to choose a new one."
        align="center"
      />

      {sent ? (
        <div role="status" className={NOTICE}>
          If there is an account for that email, we have sent a link to it.
        </div>
      ) : (
        <form noValidate onSubmit={(e) => void submit(e)} className={CARD}>
          <div className="flex flex-col gap-[15px]">
            <Field label="Email" type="email" autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} />
            {error && (
              <div role="alert" className={ERROR_TEXT}>
                {error}
              </div>
            )}
            <button type="submit" disabled={submitting} className={PRIMARY_BUTTON}>
              Send link
            </button>
          </div>
        </form>
      )}
    </div>
  );
}
