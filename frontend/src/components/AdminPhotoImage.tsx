import { useEffect, useState } from 'react';
import * as api from '../services/api';

/** An image behind an admin-only route: fetched with the bearer token and shown through an object URL. */
export function AdminPhotoImage({ path, alt, className }: { path: string; alt: string; className?: string }) {
  const [src, setSrc] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let active = true;
    let objectUrl: string | null = null;
    const controller = new AbortController();

    api.getAdminPhotoBlobUrl(path, controller.signal).then(
      (url) => {
        if (active) {
          objectUrl = url;
          setSrc(url);
        } else {
          api.releasePhotoBlobUrl(url);
        }
      },
      () => {
        if (active && !controller.signal.aborted) setFailed(true);
      },
    );

    return () => {
      active = false;
      controller.abort();
      if (objectUrl) api.releasePhotoBlobUrl(objectUrl);
    };
  }, [path]);

  if (failed) {
    return (
      <span className="flex h-full min-h-24 w-full items-center justify-center bg-cream-3 text-[13px] text-slate-2">
        Image unavailable
      </span>
    );
  }

  if (!src) {
    return <span aria-hidden className={`${className ?? ''} block bg-cream-3`} />;
  }

  return <img src={src} alt={alt} decoding="async" className={className} />;
}
