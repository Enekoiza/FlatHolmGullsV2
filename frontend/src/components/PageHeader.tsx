import type { ReactNode } from 'react';

interface PageHeaderProps {
  eyebrow?: string;
  title: string;
  description?: ReactNode;
  actions?: ReactNode;
  size?: 'page' | 'compact' | 'admin';
  align?: 'start' | 'center';
  className?: string;
}

const TITLE_SIZE = {
  page: 'text-[34px]',
  compact: 'text-[30px]',
  admin: 'text-[28px]',
} as const;

const DESCRIPTION_SIZE = {
  page: 'text-[15px]',
  compact: 'text-[14.5px]',
  admin: 'text-[14.5px]',
} as const;

export function PageHeader({
  eyebrow,
  title,
  description,
  actions,
  size = 'page',
  align = 'start',
  className = '',
}: PageHeaderProps) {
  const centred = align === 'center';

  return (
    <header
      className={`mb-5 flex flex-wrap items-start justify-between gap-3.5 rounded-2xl border border-line bg-cream px-[22px] py-5 shadow-[0_5px_20px_rgba(20,38,47,0.06)] ${
        centred ? 'text-center' : ''
      } ${className}`}
    >
      <div className={`min-w-0 ${centred ? 'w-full' : 'flex-1 basis-[240px]'}`}>
        {eyebrow && (
          <div className="mb-1.5 text-[12px] font-semibold uppercase tracking-[0.16em] text-eyebrow">{eyebrow}</div>
        )}
        <h1 className={`m-0 font-serif font-semibold text-ink ${TITLE_SIZE[size]}`}>{title}</h1>
        {description && (
          <div className={`mt-2 max-w-[640px] text-slate ${DESCRIPTION_SIZE[size]} ${centred ? 'mx-auto' : ''}`}>
            {description}
          </div>
        )}
      </div>
      {actions && (
        <div className={`flex flex-wrap items-center gap-2.5 ${centred ? 'w-full justify-center' : ''}`}>{actions}</div>
      )}
    </header>
  );
}
