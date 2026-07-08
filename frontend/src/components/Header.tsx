import type { AdminTab, Page } from '../types';
import { ADMIN_TABS } from '../data/adminTabs';
import { LogoMark, SignOutIcon } from './icons';

interface HeaderProps {
  page: Page;
  signedIn: boolean;
  adminTab: AdminTab;
  onAdminTab: (t: AdminTab) => void;
  onRecord: () => void;
  onTracking: () => void;
  onAbout: () => void;
  onAdmin: () => void;
  onLogin: () => void;
  onLogout: () => void;
}

const NAV_OUTLINE =
  'cursor-pointer rounded-[9px] border border-white/20 px-[15px] py-[9px] text-[14px] font-medium text-[#cfe0e0]';
const RECORD_BTN =
  'cursor-pointer rounded-[9px] border border-rust bg-rust px-[18px] py-2.5 text-[14px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.32)]';

export function Header({
  page,
  signedIn,
  adminTab,
  onAdminTab,
  onRecord,
  onTracking,
  onAbout,
  onAdmin,
  onLogin,
  onLogout,
}: HeaderProps) {
  const inAdmin = signedIn && page === 'admin';

  return (
    <header className="sticky top-0 z-[1200] flex flex-wrap items-center justify-between gap-x-4 gap-y-3 border-b border-white/10 bg-navy px-4 py-[13px] shadow-[0_2px_18px_rgba(6,20,26,0.25)] sm:px-6">
      <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
        <button onClick={onRecord} className="flex cursor-pointer items-center gap-3 bg-transparent">
          <LogoMark />
          <span className="text-left leading-none">
            <span className="block font-serif text-xl font-semibold tracking-[0.01em] text-cream-2">
              Flat Holm Gulls
            </span>
            <span className="mt-0.5 block text-[10.5px] uppercase tracking-[0.16em] text-mist">
              Gull ringing · Bristol Channel
            </span>
          </span>
        </button>

        {inAdmin ? (
          <nav className="flex items-center gap-1 overflow-x-auto">
            {ADMIN_TABS.map((t) => {
              const active = adminTab === t.id;
              return (
                <button
                  key={t.id}
                  onClick={() => onAdminTab(t.id)}
                  className={`cursor-pointer whitespace-nowrap rounded-[9px] px-3 py-2 text-[14px] ${
                    active
                      ? 'bg-white/[0.09] font-semibold text-cream-2'
                      : 'font-medium text-[#8fb0b1] hover:text-cream-2'
                  }`}
                >
                  {t.label}
                </button>
              );
            })}
          </nav>
        ) : (
          <>
            <button onClick={onRecord} className={RECORD_BTN}>
              Record a sighting
            </button>

            <button onClick={onTracking} className={NAV_OUTLINE}>
              Tracking
            </button>

            <button onClick={onAbout} className={NAV_OUTLINE}>
              About
            </button>
          </>
        )}
      </div>

      {inAdmin ? (
        <div className="flex items-center gap-3.5">
          <button
            onClick={onRecord}
            className="cursor-pointer rounded-[9px] border border-white/20 px-3.5 py-2 text-[13px] text-[#cfe0e0]"
          >
            Visit public site
          </button>
          <button
            onClick={onLogout}
            className="flex cursor-pointer items-center gap-2 rounded-[9px] border border-white/20 px-[15px] py-[9px] text-[14px] font-medium text-[#cfe0e0]"
          >
            <SignOutIcon />
            Logout
          </button>
        </div>
      ) : signedIn ? (
        <nav className="flex items-center gap-2">
          <button onClick={onAdmin} className={NAV_OUTLINE}>
            Admin
          </button>
          <button onClick={onLogout} className={`${NAV_OUTLINE} flex items-center gap-2`}>
            <SignOutIcon />
            Logout
          </button>
        </nav>
      ) : (
        <nav className="flex items-center gap-2">
          <button onClick={onLogin} className={NAV_OUTLINE}>
            Login
          </button>
        </nav>
      )}
    </header>
  );
}
