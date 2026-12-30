import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { PageHeader } from '../components/PageHeader';
import { PageMeta } from '../components/PageMeta';
import { Field } from '../components/account/Field';
import { NewPasswordFields } from '../components/account/NewPasswordFields';
import { passwordProblem } from '../components/account/password-rules';
import { CARD, ERROR_TEXT, NOTICE, PRIMARY_BUTTON, SECONDARY_BUTTON } from '../components/account/styles';
import * as api from '../services/api';

const HEADING = 'text-[16px] font-bold text-ink';

export function MyAccountPage({ onDeleted }: { onDeleted: () => void }) {
  const [account, setAccount] = useState<api.Account | null>(null);
  const [loadError, setLoadError] = useState('');
  const [saved, setSaved] = useState('');
  const [nameError, setNameError] = useState('');
  const [editingName, setEditingName] = useState(false);
  const [current, setCurrent] = useState('');
  const [password, setPassword] = useState('');
  const [confirmation, setConfirmation] = useState('');
  const [passwordError, setPasswordError] = useState('');
  const [deleting, setDeleting] = useState(false);
  const [deletePassword, setDeletePassword] = useState('');

  useEffect(() => {
    let active = true;
    api
      .getAccount()
      .then((loaded) => {
        if (active) setAccount(loaded);
      })
      .catch((e) => {
        if (active) setLoadError(e instanceof Error ? e.message : 'Could not load your account.');
      });
    return () => {
      active = false;
    };
  }, []);

  const saveName = async (e: FormEvent) => {
    e.preventDefault();
    if (!account) return;
    const firstName = account.firstName.trim();
    const surname = account.surname.trim();
    setSaved('');
    if (!firstName || !surname) {
      setNameError('Enter your first name and surname.');
      return;
    }
    setNameError('');
    try {
      await api.updateAccountName(firstName, surname);
      setEditingName(false);
      setSaved('Your name has been saved.');
    } catch (err) {
      setNameError(err instanceof Error ? err.message : 'Could not save your name.');
    }
  };

  const savePassword = async (e: FormEvent) => {
    e.preventDefault();
    setSaved('');
    const problem = current ? passwordProblem(password, confirmation) : 'Enter your current password.';
    setPasswordError(problem);
    if (problem) return;
    try {
      await api.changePassword(current, password);
      setCurrent('');
      setPassword('');
      setConfirmation('');
      setSaved('Your new password has been saved.');
    } catch (err) {
      setPasswordError(err instanceof Error ? err.message : 'Could not change the password.');
    }
  };

  const remove = async () => {
    await api.deleteAccount(deletePassword);
    onDeleted();
  };

  return (
    <div className="mx-auto flex max-w-[520px] flex-col gap-4">
      <PageMeta title="My account" path="/account" noindex />
      <PageHeader eyebrow="Your account" title="My account" description={account?.email ?? ''} align="center" />

      {loadError && (
        <div role="alert" className={NOTICE}>
          {loadError}
        </div>
      )}
      {saved && (
        <div role="status" className={NOTICE}>
          {saved}
        </div>
      )}

      {account && (
        <>
          <form noValidate onSubmit={(e) => void saveName(e)} className={`${CARD} flex flex-col gap-3`}>
            <h2 className={HEADING}>Your name</h2>
            <Field
              label="First name"
              autoComplete="given-name"
              maxLength={100}
              disabled={!editingName}
              value={account.firstName}
              onChange={(e) => setAccount({ ...account, firstName: e.target.value })}
            />
            <Field
              label="Surname"
              autoComplete="family-name"
              maxLength={100}
              disabled={!editingName}
              value={account.surname}
              onChange={(e) => setAccount({ ...account, surname: e.target.value })}
            />
            {nameError && (
              <div role="alert" className={ERROR_TEXT}>
                {nameError}
              </div>
            )}
            {/* Distinct keys: reusing the button would let the click on Edit submit the form. */}
            {editingName ? (
              <button key="save" type="submit" className={PRIMARY_BUTTON}>
                Save
              </button>
            ) : (
              <button
                key="edit"
                type="button"
                onClick={() => {
                  setSaved('');
                  setEditingName(true);
                }}
                className={PRIMARY_BUTTON}
              >
                Edit
              </button>
            )}
          </form>

          <form noValidate onSubmit={(e) => void savePassword(e)} className={`${CARD} flex flex-col gap-3`}>
            <h2 className={HEADING}>Password</h2>
            <Field
              label="Current password"
              type="password"
              autoComplete="current-password"
              value={current}
              onChange={(e) => setCurrent(e.target.value)}
            />
            <NewPasswordFields
              password={password}
              confirmation={confirmation}
              onPasswordChange={setPassword}
              onConfirmationChange={setConfirmation}
            />
            {passwordError && (
              <div role="alert" className={ERROR_TEXT}>
                {passwordError}
              </div>
            )}
            <button type="submit" className={PRIMARY_BUTTON}>
              Change password
            </button>
          </form>

          <div className={`${CARD} flex flex-col gap-3`}>
            <h2 className={HEADING}>Delete account</h2>
            <p className="text-[13.5px] text-slate">This cannot be undone.</p>
            <button
              type="button"
              onClick={() => {
                setDeletePassword('');
                setDeleting(true);
              }}
              className={SECONDARY_BUTTON}
            >
              Delete my account
            </button>
          </div>
        </>
      )}

      {deleting && (
        <ConfirmDialog
          title="Delete your account?"
          confirmLabel="Delete account"
          onConfirm={remove}
          onClose={() => setDeleting(false)}
        >
          <p className="text-[14px] text-slate">
            Your account and the birds you follow will be removed. The sightings you have sent stay on the site and
            keep your name and email. To have those removed too, contact us.
          </p>
          <Field
            label="Your password"
            type="password"
            autoComplete="current-password"
            value={deletePassword}
            onChange={(e) => setDeletePassword(e.target.value)}
          />
        </ConfirmDialog>
      )}
    </div>
  );
}
