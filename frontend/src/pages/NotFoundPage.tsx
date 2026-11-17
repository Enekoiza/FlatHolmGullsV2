import { Link } from 'react-router-dom';
import { PageMeta } from '../components/PageMeta';
import { PageHeader } from '../components/PageHeader';

export function NotFoundPage() {
  return (
    <div className="mx-auto flex max-w-[440px] flex-col items-center pt-6 text-center">
      <PageMeta title="Page not found" path="/404" noindex />
      <PageHeader
        eyebrow="404"
        title="Page not found"
        description="The page you're looking for doesn't exist, or the link may be out of date."
        align="center"
        className="w-full"
        actions={
          <Link
            to="/"
            className="mt-2 cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white no-underline shadow-[0_4px_12px_rgba(216,69,42,0.28)]"
          >
            Report a sighting
          </Link>
        }
      />
    </div>
  );
}
