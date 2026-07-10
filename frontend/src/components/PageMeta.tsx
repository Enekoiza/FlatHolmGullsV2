const SITE_URL = 'https://flatholmgulls.com';
const SITE_NAME = 'Flat Holm Gulls';

interface PageMetaProps {
  title: string;
  description?: string;
  path: string;
  noindex?: boolean;
}

/** Per-route <title>/<meta>/<link> tags. React 19 hoists these into <head> automatically. */
export function PageMeta({ title, description, path, noindex = false }: PageMetaProps) {
  return (
    <>
      <title>{`${title} · ${SITE_NAME}`}</title>
      {description && <meta name="description" content={description} />}
      <link rel="canonical" href={`${SITE_URL}${path}`} />
      {noindex && <meta name="robots" content="noindex, nofollow" />}
    </>
  );
}
