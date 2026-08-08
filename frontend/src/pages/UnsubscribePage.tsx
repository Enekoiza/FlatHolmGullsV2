import { useEffect, useState } from 'react';
import * as api from '../services/api';
import type { MySubscription } from '../services/api';

function Switch({ checked, onChange }: { checked: boolean; onChange: () => void }) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      onClick={onChange}
      className={`relative h-6 w-11 flex-none cursor-pointer rounded-full transition-colors ${
        checked ? 'bg-[#1c6b4a]' : 'bg-line-2'
      }`}
    >
      <span
        className={`absolute top-0.5 h-5 w-5 rounded-full bg-white shadow-sm transition-transform ${
          checked ? 'translate-x-[22px]' : 'translate-x-0.5'
        }`}
      />
    </button>
  );
}

export function UnsubscribePage({ token }: { token: string }) {
  const [status, setStatus] = useState<'loading' | 'ready' | 'not-found' | 'error'>('loading');
  const [email, setEmail] = useState('');
  const [subscriptions, setSubscriptions] = useState<MySubscription[]>([]);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState('');
  const [saved, setSaved] = useState(false);

  useEffect(() => {
    let active = true;
    api
      .getMySubscriptions(token)
      .then((result) => {
        if (!active) return;
        setEmail(result.email);
        setSubscriptions(result.subscriptions);
        setStatus('ready');
      })
      .catch((err) => {
        if (!active) return;
        setStatus(err instanceof api.ApiError && err.status === 404 ? 'not-found' : 'error');
      });
    return () => {
      active = false;
    };
  }, [token]);

  const toggle = (id: number) => {
    setSaved(false);
    setSubscriptions((prev) => prev.map((s) => (s.id === id ? { ...s, isActive: !s.isActive } : s)));
  };

  const save = async () => {
    setSaving(true);
    setSaveError('');
    try {
      await api.updateMySubscriptions(
        token,
        subscriptions.map((s) => ({ id: s.id, isActive: s.isActive })),
      );
      setSaved(true);
    } catch (err) {
      setSaveError(err instanceof Error ? err.message : 'Could not save your changes. Please try again.');
    } finally {
      setSaving(false);
    }
  };

  if (status === 'loading') {
    return <div className="py-16 text-center text-[15px] text-slate">Loading your preferences…</div>;
  }

  if (status === 'not-found') {
    return (
      <div className="mx-auto max-w-[560px] rounded-2xl border border-line bg-cream p-6 text-center shadow-[0_6px_22px_rgba(20,38,47,0.07)]">
        <h1 className="m-0 font-serif text-[24px] font-semibold text-ink">Link no longer valid</h1>
        <p className="mt-2 text-[14.5px] text-slate">
          We couldn't find any email preferences for this link. It may have expired or already been used.
        </p>
      </div>
    );
  }

  if (status === 'error') {
    return (
      <div className="mx-auto max-w-[560px] rounded-2xl border border-line bg-cream p-6 text-center shadow-[0_6px_22px_rgba(20,38,47,0.07)]">
        <h1 className="m-0 font-serif text-[24px] font-semibold text-ink">Something went wrong</h1>
        <p className="mt-2 text-[14.5px] text-slate">Please try again in a moment.</p>
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-[640px]">
      <div className="mb-5">
        <div className="mb-1.5 text-[12px] font-semibold uppercase tracking-[0.16em] text-[#7a6a4c]">
          Email preferences
        </div>
        <h1 className="m-0 font-serif text-[30px] font-semibold text-ink">Manage your notifications</h1>
        <p className="mt-2 text-[14.5px] text-slate">
          Choose which gulls <strong className="text-ink">{email}</strong> gets emailed about when someone reports a
          new sighting.
        </p>
      </div>

      <div className="rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)]">
        {subscriptions.length === 0 ? (
          <p className="text-[14px] text-slate">You aren't following any gulls at the moment.</p>
        ) : (
          <div className="flex flex-col divide-y divide-line">
            {subscriptions.map((s) => (
              <div key={s.id} className="flex items-center justify-between gap-4 py-3.5 first:pt-0 last:pb-0">
                <span className="font-mono text-[14.5px] text-ink">{s.ring}</span>
                <Switch checked={s.isActive} onChange={() => toggle(s.id)} />
              </div>
            ))}
          </div>
        )}

        {saveError && (
          <div className="mt-4 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-3.5 py-2.5 text-[13px] text-[#9c3a24]">
            {saveError}
          </div>
        )}

        {subscriptions.length > 0 && (
          <div className="mt-5 flex items-center gap-3 border-t border-line pt-5">
            <button
              type="button"
              onClick={save}
              disabled={saving}
              className="cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)] disabled:cursor-not-allowed disabled:opacity-60"
            >
              {saving ? 'Saving…' : 'Save changes'}
            </button>
            {saved && <span className="text-[13px] font-medium text-[#1c6b4a]">Saved.</span>}
          </div>
        )}
      </div>
    </div>
  );
}
