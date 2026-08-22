import { Link } from 'react-router-dom';
import { PageMeta } from '../components/PageMeta';

export function NotFoundPage() {
  return (
    <div className="mx-auto flex max-w-[440px] flex-col items-center pt-6 text-center">
      <PageMeta title="Page not found" path="/404" noindex />
      <div className="mb-1.5 text-[12px] font-semibold uppercase tracking-[0.16em] text-eyebrow">
        404
      </div>
      <h1 className="m-0 font-serif text-[34px] font-semibold text-ink">Page not found</h1>
      <p className="mt-2 text-[15px] text-slate">
        The page you're looking for doesn't exist, or the link may be out of date.
      </p>
      <Link
        to="/"
        className="mt-6 cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white no-underline shadow-[0_4px_12px_rgba(216,69,42,0.28)]"
      >
        Report a sighting
      </Link>
    </div>
  );
}
