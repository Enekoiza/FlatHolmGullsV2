import { useState } from 'react';
import { FileDownIcon } from './icons';

export type DocumentFormat = 'pdf' | 'xlsx';

/** The PDF and Excel downloads of a record. Lays itself out inside the parent's flex row. */
export function DownloadButtons({ onDownload }: { onDownload: (format: DocumentFormat) => Promise<void> }) {
  const [downloading, setDownloading] = useState<DocumentFormat | null>(null);
  const [error, setError] = useState('');

  const download = async (format: DocumentFormat) => {
    setDownloading(format);
    setError('');
    try {
      await onDownload(format);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'The download failed.');
    } finally {
      setDownloading(null);
    }
  };

  return (
    <>
      <button
        type="button"
        onClick={() => void download('pdf')}
        disabled={downloading !== null}
        className="flex cursor-pointer items-center gap-2 rounded-[10px] border border-rust bg-rust px-[18px] py-2.5 text-[14px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.26)] disabled:cursor-not-allowed disabled:opacity-50"
      >
        <FileDownIcon />
        {downloading === 'pdf' ? 'Preparing…' : 'Download as PDF'}
      </button>
      <button
        type="button"
        onClick={() => void download('xlsx')}
        disabled={downloading !== null}
        className="flex cursor-pointer items-center gap-2 rounded-[10px] border border-[#cdbfa2] bg-white px-[18px] py-2.5 text-[14px] font-semibold text-ink disabled:cursor-not-allowed disabled:opacity-50"
      >
        <FileDownIcon />
        {downloading === 'xlsx' ? 'Preparing…' : 'Download as Excel'}
      </button>
      {error && (
        <span role="alert" className="text-[12.5px] text-[#c0392b]">
          {error}
        </span>
      )}
    </>
  );
}
