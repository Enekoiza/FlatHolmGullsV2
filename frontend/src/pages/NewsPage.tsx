import { useEffect, useMemo, useRef, useState } from 'react';
import type { ChangeEvent, FormEvent } from 'react';
import * as api from '../services/api';
import type { NewsItem } from '../services/api';
import { PageMeta } from '../components/PageMeta';
import { CloseIcon, ImageIcon, MapIcon, TrashIcon } from '../components/icons';

const CARD =
  'rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)]';
const EMPTY = 'py-10 text-center text-[13.5px] text-slate';
const LABEL = 'mb-1.5 block text-[11.5px] font-bold uppercase tracking-[0.05em] text-slate-2';
const INPUT =
  'w-full rounded-[10px] border border-line-2 bg-white px-[13px] py-2.5 text-[14px] text-ink outline-none focus:border-teal';
// Mirrors the backend's Upload:MaxFileSizeBytes (PhotoUploadOptions.MaxFileSizeBytes) and
// UploadNewsEmbedCommandValidator.MaxSizeBytes — the server enforces the real limit regardless.
// Checked client-side, before the upload starts, so an oversized file is rejected instantly with
// the real reason instead of a possible bare network error from a large upload being aborted
// mid-flight, and without wasting bandwidth uploading bytes that were always going to be rejected.
const MAX_NEWS_PHOTO_BYTES = 5 * 1024 * 1024;
const MAX_NEWS_EMBED_BYTES = 2 * 1024 * 1024;

// Body is sanitized server-side before storage, so it's safe to render directly — this wrapper
// just gives the small allowed tag set (p/ul/ol/li/h3/h4/a/strong/em/u) sane spacing, since
// Tailwind resets remove default browser margins on them.
const BODY_CONTENT =
  '[&_p]:mb-3 [&_p:last-child]:mb-0 [&_ul]:mb-3 [&_ul]:list-disc [&_ul]:pl-5 [&_ol]:mb-3 [&_ol]:list-decimal [&_ol]:pl-5 ' +
  '[&_li]:mb-1 [&_h3]:mb-2 [&_h3]:mt-4 [&_h3]:font-serif [&_h3]:text-[19px] [&_h3]:font-semibold [&_h3]:text-ink ' +
  '[&_h4]:mb-2 [&_h4]:mt-3 [&_h4]:font-serif [&_h4]:text-[16px] [&_h4]:font-semibold [&_h4]:text-ink ' +
  '[&_a]:text-teal [&_a]:underline [&_strong]:font-semibold ' +
  '[&_img]:my-3 [&_img]:block [&_img]:max-w-full [&_img]:h-auto [&_img]:rounded-[10px] ' +
  '[&_iframe]:my-3 [&_iframe]:block [&_iframe]:max-w-full [&_iframe]:w-full [&_iframe]:rounded-[10px] [&_iframe]:border [&_iframe]:border-line-2 ' +
  // Figures own the vertical margin instead of their img/iframe, so the caption sits flush
  // against its media rather than floating with the same gap on both sides.
  '[&_figure]:my-3 [&_figure]:mx-0 [&_figure_img]:my-0 [&_figure_iframe]:my-0 ' +
  '[&_figcaption]:mt-1.5 [&_figcaption]:text-center [&_figcaption]:text-[12.5px] [&_figcaption]:italic [&_figcaption]:text-slate';

type LoadState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'ready'; items: NewsItem[] };

interface NewsPageProps {
  signedIn: boolean;
}

export function NewsPage({ signedIn }: NewsPageProps) {
  const [state, setState] = useState<LoadState>({ status: 'loading' });
  const [creating, setCreating] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [formTitle, setFormTitle] = useState('');
  const [formBody, setFormBody] = useState('');
  const [formError, setFormError] = useState('');
  const [saving, setSaving] = useState(false);
  const [deletingId, setDeletingId] = useState<number | null>(null);
  const [actionError, setActionError] = useState('');
  const [uploadingPhoto, setUploadingPhoto] = useState(false);
  const [uploadingEmbed, setUploadingEmbed] = useState(false);

  const titleInputRef = useRef<HTMLInputElement>(null);
  const textareaRef = useRef<HTMLTextAreaElement>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);
  const embedFileInputRef = useRef<HTMLInputElement>(null);
  // Set right before a body-changing insert; consumed by the effect below once React has
  // re-rendered the (controlled) textarea with the new value, since the DOM node doesn't have
  // the inserted text yet at the point insertAtCursor runs.
  const pendingCursorRef = useRef<number | null>(null);

  useEffect(() => {
    let active = true;
    api
      .getNews()
      .then((items) => {
        if (active) setState({ status: 'ready', items });
      })
      .catch((err) => {
        if (active) {
          setState({
            status: 'error',
            message: err instanceof Error ? err.message : 'Could not load the news.',
          });
        }
      });
    return () => {
      active = false;
    };
  }, []);

  // Restores the cursor to just after whatever insertAtCursor last inserted, once the
  // controlled textarea has actually re-rendered with the new body.
  useEffect(() => {
    if (pendingCursorRef.current === null) return;
    const pos = pendingCursorRef.current;
    pendingCursorRef.current = null;
    const textarea = textareaRef.current;
    if (!textarea) return;
    // Skipped only when focus has moved to the title field — an admin who kept typing there
    // while an upload was still in flight would otherwise have the rest of their typing yanked
    // into the body textarea the moment it resolves. Any other case (still in the body, on one
    // of the upload buttons, or nowhere in particular right after the native file picker closes)
    // still gets the usual "land the cursor where the insert happened" behaviour.
    if (document.activeElement === titleInputRef.current) return;
    textarea.focus();
    textarea.setSelectionRange(pos, pos);
  }, [formBody]);

  // cursorOffset is a position *within* snippet (defaults to its end) — used to land the
  // cursor inside a figcaption rather than after the whole inserted block.
  const insertAtCursor = (snippet: string, cursorOffset: number = snippet.length) => {
    const textarea = textareaRef.current;
    // The controlled textarea's own .value is the live body — it reflects every keystroke typed
    // since the (possibly slow) upload that led here was kicked off, unlike formBody, which this
    // closure captured back when that upload started. Reading start/end/base from the same live
    // source in one synchronous step, rather than through a setState updater, also avoids that
    // updater re-running against a since-moved selection if a keystroke lands mid-update.
    const base = textarea?.value ?? formBody;
    const start = textarea?.selectionStart ?? base.length;
    const end = textarea?.selectionEnd ?? base.length;
    pendingCursorRef.current = start + cursorOffset;
    setFormBody(base.slice(0, start) + snippet + base.slice(end));
  };

  const handlePhotoSelected = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0] ?? null;
    e.target.value = ''; // lets the same file be picked again later
    if (!file) return;
    if (file.size > MAX_NEWS_PHOTO_BYTES) {
      setFormError('The photo must be 5 MB or smaller.');
      return;
    }

    setUploadingPhoto(true);
    setFormError('');
    try {
      const url = await api.uploadNewsPhoto(file);
      // Wrapped in its own blank-line-delimited block so the auto-paragraph formatter (and the
      // browser's own block-level parsing) never splices it into a surrounding <p>.
      const before = `\n\n<figure><img src="${url}" alt=""><figcaption>`;
      const after = '</figcaption></figure>\n\n';
      insertAtCursor(before + after, before.length);
    } catch (err) {
      setFormError(err instanceof Error ? err.message : 'Could not upload that photo.');
    } finally {
      setUploadingPhoto(false);
    }
  };

  const handleEmbedSelected = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0] ?? null;
    e.target.value = ''; // lets the same file be picked again later
    if (!file) return;
    if (file.size > MAX_NEWS_EMBED_BYTES) {
      setFormError('The file must be 2 MB or smaller.');
      return;
    }

    setUploadingEmbed(true);
    setFormError('');
    try {
      const url = await api.uploadNewsEmbed(file);
      const before = `\n\n<figure><iframe src="${url}"></iframe><figcaption>`;
      const after = '</figcaption></figure>\n\n';
      insertAtCursor(before + after, before.length);
    } catch (err) {
      setFormError(err instanceof Error ? err.message : 'Could not upload that file.');
    } finally {
      setUploadingEmbed(false);
    }
  };

  const startCreate = () => {
    setCreating(true);
    setEditingId(null);
    setFormTitle('');
    setFormBody('');
    setFormError('');
  };

  const startEdit = (item: NewsItem) => {
    setEditingId(item.id);
    setCreating(false);
    setFormTitle(item.title);
    setFormBody(item.body);
    setFormError('');
  };

  const cancelForm = () => {
    setCreating(false);
    setEditingId(null);
    setFormError('');
  };

  const submitForm = async (e: FormEvent) => {
    e.preventDefault();
    if (state.status !== 'ready') return;
    const title = formTitle.trim();
    const body = formBody.trim();
    if (!title || !body) {
      setFormError('Please fill in both the title and the body.');
      return;
    }

    setSaving(true);
    setFormError('');
    try {
      if (editingId !== null) {
        const updated = await api.updateNews(editingId, title, body);
        // Functional update — a slower in-flight request (e.g. this edit racing a delete of a
        // different item) must apply on top of whatever state actually exists when it resolves,
        // not the snapshot captured when submitForm started, which could otherwise resurrect an
        // item removed in the meantime.
        setState((prev) =>
          prev.status === 'ready'
            ? { status: 'ready', items: prev.items.map((n) => (n.id === updated.id ? updated : n)) }
            : prev,
        );
      } else {
        const created = await api.createNews(title, body);
        setState((prev) => (prev.status === 'ready' ? { status: 'ready', items: [created, ...prev.items] } : prev));
      }
      setCreating(false);
      setEditingId(null);
    } catch (err) {
      setFormError(err instanceof Error ? err.message : 'Could not save that news item.');
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (item: NewsItem) => {
    if (state.status !== 'ready') return;
    if (!window.confirm(`Delete "${item.title}"? This can't be undone.`)) return;
    setDeletingId(item.id);
    setActionError('');
    try {
      await api.deleteNews(item.id);
      setState((prev) =>
        prev.status === 'ready' ? { status: 'ready', items: prev.items.filter((n) => n.id !== item.id) } : prev,
      );
      // Functional update — editingId read directly from the closure could still hold its
      // pre-delete value if the admin opened the editor on this same item while the delete was
      // in flight, closing an editor that's since moved on to a different item.
      setEditingId((prev) => (prev === item.id ? null : prev));
    } catch (err) {
      setActionError(err instanceof Error ? err.message : 'Could not delete that news item.');
    } finally {
      setDeletingId(null);
    }
  };

  const formOpen = creating || editingId !== null;

  // Recomputed only when the loaded items actually change — not on every keystroke while the
  // create/edit form above is open, which is when this component otherwise re-renders most often.
  const resolvedBodies = useMemo(() => {
    const resolved = new Map<number, string>();
    if (state.status === 'ready') {
      for (const item of state.items) {
        resolved.set(item.id, api.resolveNewsBodyAssets(item.body));
      }
    }
    return resolved;
  }, [state]);

  return (
    <div>
      <PageMeta
        title="News"
        description="Updates and announcements from the Flat Holm Ringing Group."
        path="/news"
      />
      <div className="mb-5 flex flex-wrap items-start justify-between gap-3">
        <div>
          <div className="mb-1.5 text-[12px] font-semibold uppercase tracking-[0.16em] text-eyebrow">
            News
          </div>
          <h1 className="m-0 font-serif text-[34px] font-semibold text-ink">Latest news</h1>
          <p className="mt-2 max-w-[640px] text-[15px] text-slate">
            Updates and announcements from the Flat Holm Ringing Group.
          </p>
        </div>
        {signedIn && !formOpen && (
          <button
            onClick={startCreate}
            className="flex-none cursor-pointer rounded-[10px] border border-rust bg-rust px-5 py-2.5 text-[14px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.26)]"
          >
            Create new
          </button>
        )}
      </div>

      {actionError && (
        <div className="mb-5 flex items-center justify-between gap-3 rounded-[10px] border border-[#e0b4a8] bg-[#fbeae5] px-4 py-2.5 text-[13.5px] text-[#9c3a24]">
          <span>{actionError}</span>
          <button
            onClick={() => setActionError('')}
            aria-label="Dismiss"
            className="flex-none cursor-pointer rounded-full p-0.5 text-[#9c3a24] hover:bg-[#f3d9d0]"
          >
            <CloseIcon width={14} height={14} />
          </button>
        </div>
      )}

      {formOpen && (
        <form onSubmit={submitForm} className={`${CARD} mb-6`}>
          <div className="mb-1 text-[13px] font-bold uppercase tracking-[0.05em] text-slate-2">
            {editingId !== null ? 'Edit news item' : 'Create a news item'}
          </div>
          <div className="mt-4">
            <label className={LABEL}>Title</label>
            <input
              ref={titleInputRef}
              type="text"
              value={formTitle}
              onChange={(e) => setFormTitle(e.target.value)}
              maxLength={200}
              className={INPUT}
              placeholder="e.g. Ringing season opens next week"
            />
          </div>
          <div className="mt-4">
            <div className="mb-1.5 flex items-center justify-between gap-3">
              <label className={LABEL}>Body</label>
              <div className="flex flex-none items-center gap-2">
                <button
                  type="button"
                  onClick={() => fileInputRef.current?.click()}
                  // Also disabled while the *other* upload is in flight — both insert into the
                  // same textarea via the same cursor position, and two concurrent inserts landing
                  // in the same render pass would consume a stale, overlapping selection range.
                  disabled={uploadingPhoto || uploadingEmbed}
                  className="cursor-pointer rounded-[8px] border border-line-2 bg-white px-3 py-1.5 text-[12.5px] font-semibold text-ink hover:bg-cream-3 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  <span className="inline-flex items-center gap-1.5">
                    <ImageIcon width={14} height={14} />
                    {uploadingPhoto ? 'Uploading…' : 'Add photo'}
                  </span>
                </button>
                <button
                  type="button"
                  onClick={() => embedFileInputRef.current?.click()}
                  disabled={uploadingEmbed || uploadingPhoto}
                  className="cursor-pointer rounded-[8px] border border-line-2 bg-white px-3 py-1.5 text-[12.5px] font-semibold text-ink hover:bg-cream-3 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  <span className="inline-flex items-center gap-1.5">
                    <MapIcon width={14} height={14} />
                    {uploadingEmbed ? 'Uploading…' : 'Add map / HTML'}
                  </span>
                </button>
              </div>
              <input
                ref={fileInputRef}
                type="file"
                accept="image/*"
                onChange={handlePhotoSelected}
                className="hidden"
              />
              <input
                ref={embedFileInputRef}
                type="file"
                accept=".html,text/html"
                onChange={handleEmbedSelected}
                className="hidden"
              />
            </div>
            <textarea
              ref={textareaRef}
              value={formBody}
              onChange={(e) => setFormBody(e.target.value)}
              rows={8}
              maxLength={100000}
              className={`${INPUT} resize-y font-mono`}
              placeholder="Plain text with a blank line between paragraphs, or a few basic HTML tags (p, br, strong, em, u, ul, ol, li, a, h3, h4) — anything else is stripped out. Use “Add photo”/“Add map / HTML” to insert at the cursor — the cursor lands in the caption, ready to type."
            />
          </div>
          {formError && <p className="mt-3 text-[13px] text-[#9c3a24]">{formError}</p>}
          <div className="mt-4 flex items-center gap-3">
            <button
              type="submit"
              // Also disabled mid-upload — the insert that upload will make on the current body
              // must land before the form is submitted, or the caption ends up in whatever the
              // saved body is missing.
              disabled={saving || uploadingPhoto || uploadingEmbed}
              className="cursor-pointer rounded-[10px] border border-rust bg-rust px-5 py-2.5 text-[14px] font-semibold text-white disabled:cursor-not-allowed disabled:opacity-50"
            >
              {saving ? 'Saving…' : editingId !== null ? 'Save changes' : 'Publish'}
            </button>
            <button
              type="button"
              onClick={cancelForm}
              disabled={saving || uploadingPhoto || uploadingEmbed}
              className="cursor-pointer rounded-[10px] border border-line-2 bg-white px-4 py-2.5 text-[13.5px] font-semibold text-ink disabled:cursor-not-allowed disabled:opacity-50"
            >
              Cancel
            </button>
          </div>
        </form>
      )}

      {state.status === 'loading' && <div className={EMPTY}>Loading news…</div>}
      {state.status === 'error' && (
        <div className={`${EMPTY} text-[#c0392b]`}>{state.message}</div>
      )}

      {state.status === 'ready' && (
        state.items.length === 0 ? (
          <div className={EMPTY}>No news yet.</div>
        ) : (
          <div className="flex flex-col gap-5">
            {state.items.map((item) => (
              <article key={item.id} className={CARD}>
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <h2 className="m-0 font-serif text-[22px] font-semibold text-ink">{item.title}</h2>
                  {signedIn && (
                    <div className="flex flex-none items-center gap-2">
                      <button
                        onClick={() => startEdit(item)}
                        className="cursor-pointer rounded-[8px] border border-line-2 bg-white px-3 py-1.5 text-[12.5px] font-semibold text-ink hover:bg-cream-3"
                      >
                        Edit
                      </button>
                      <button
                        onClick={() => handleDelete(item)}
                        disabled={deletingId === item.id}
                        aria-label={`Delete ${item.title}`}
                        title="Delete"
                        className="flex-none cursor-pointer rounded-[8px] border border-line-2 bg-white p-1.5 text-[#b8371f] hover:bg-[#fbeae5] disabled:cursor-not-allowed disabled:opacity-50"
                      >
                        <TrashIcon width={14} height={14} />
                      </button>
                    </div>
                  )}
                </div>
                <div
                  className={`mt-3 text-[14.5px] text-ink-2 ${BODY_CONTENT}`}
                  dangerouslySetInnerHTML={{ __html: resolvedBodies.get(item.id) ?? '' }}
                />
                <p className="m-0 mt-5 border-t border-line-3 pt-3 text-[12.5px] text-sand">
                  Aurora Gonzalo Tarodo - {item.createdDisplay}
                </p>
              </article>
            ))}
          </div>
        )
      )}
    </div>
  );
}
