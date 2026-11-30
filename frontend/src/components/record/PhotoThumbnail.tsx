import { useEffect, useRef } from 'react';

// The object URL is created and revoked by the same effect and handed straight to the DOM —
// creating it in useMemo would leak blob URLs, since React may discard a memo's result (e.g.
// Strict Mode's double-invoke in development) without ever running the cleanup.
export function PhotoThumbnail({ file, alt = '' }: { file: File; alt?: string }) {
  const imageRef = useRef<HTMLImageElement>(null);

  useEffect(() => {
    const url = URL.createObjectURL(file);
    if (imageRef.current) imageRef.current.src = url;
    return () => URL.revokeObjectURL(url);
  }, [file]);

  return <img ref={imageRef} alt={alt} className="h-full w-full object-cover" />;
}
