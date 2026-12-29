import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { PageMeta } from '../components/PageMeta';
import { PageHeader } from '../components/PageHeader';
import { Field } from '../components/account/Field';
import { CARD, ERROR_TEXT, NOTICE, PRIMARY_BUTTON, TEXT_LINK } from '../components/account/styles';
import * as api from '../services/api';

export function RegisterPage() {
  const [firstName, setFirstName] = useState('');
  const [surname, setSurname] = useState('');
  const [email, setEmail] = useState('');
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [sent, setSent] = useState(false);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const details = { firstName: firstName.trim(), surname: surname.trim(), email: email.trim() };
    if (!details.firstName || !details.surname || !details.email) {
      setError('Enter your first name, surname and email.');
      return;
    }
    setError('');
    setSubmitting(true);
    try {
      await api.register(details);
      setSent(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'We could not create the account. Please try again.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="mx-auto flex max-w-[440px] flex-col gap-4 pt-6">
      <PageMeta title="Create an account" path="/register" noindex />
      <PageHeader
        eyebrow="Your account"
        title="Create an account"
        description="Optional. It fills in your details and keeps a history of your sightings."
        align="center"
      />

      {sent ? (
        <div role="status" className={NOTICE}>
          Check your email and follow the link to create your password.
        </div>
      ) : (
        <form noValidate onSubmit={(e) => void submit(e)} className={CARD}>
          <div className="flex flex-col gap-[15px]">
            <Field label="First name" autoComplete="given-name" maxLength={100} value={firstName} onChange={(e) => setFirstName(e.target.value)} />
            <Field label="Surname" autoComplete="family-name" maxLength={100} value={surname} onChange={(e) => setSurname(e.target.value)} />
            <Field label="Email" type="email" autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} />
            {error && (
              <div role="alert" className={ERROR_TEXT}>
                {error}
              </div>
            )}
            <button type="submit" disabled={submitting} className={PRIMARY_BUTTON}>
              Create account
            </button>
            <p className="text-center text-[12.5px] text-slate-2">
              See our{' '}
              <Link to="/privacy" className={TEXT_LINK}>
                privacy notice
              </Link>
              .
            </p>
          </div>
        </form>
      )}
    </div>
  );
}
