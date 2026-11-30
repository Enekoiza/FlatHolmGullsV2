import { Link, NavLink, useLocation } from 'react-router-dom';
import { ADMIN_TABS } from '../data/adminTabs';
import { NotificationBell } from './NotificationBell';
import { SignOutIcon } from './icons';

interface HeaderProps {
  signedIn: boolean;
  onLogout: () => void;
}

const NAV_OUTLINE =
  'cursor-pointer rounded-[9px] border border-white/20 px-[15px] py-[9px] text-[14px] font-medium text-[#cfe0e0]';
const RECORD_BTN =
  'cursor-pointer rounded-[9px] border border-rust bg-rust px-[18px] py-2.5 text-[14px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.32)]';
const NEW_BADGE =
  'rounded-full bg-rust px-[7px] py-[2px] text-[10px] font-bold uppercase tracking-[0.04em] text-white';

// Marks the News and Statistics links as new until the end of the autumn/winter dispersal
// sighting season — no `Z` suffix, so this parses as local time, not UTC. Safe to delete this
// constant and the badge markup below once the date has passed.
const NEW_UNTIL = new Date('2026-11-30T23:59:59');

export function Header({ signedIn, onLogout }: HeaderProps) {
  const location = useLocation();
  const inAdmin = signedIn && location.pathname.startsWith('/admin');
  const showNewBadge = new Date() <= NEW_UNTIL;

  return (
    <header className="sticky top-0 z-[1200] flex flex-wrap items-center justify-between gap-x-4 gap-y-3 border-b border-white/10 bg-navy px-4 py-[13px] shadow-[0_2px_18px_rgba(6,20,26,0.25)] sm:px-6">
      <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
        <Link to="/" className="flex cursor-pointer items-center gap-3 bg-transparent">
          <img src="/apple-touch-icon.png" alt="" width={40} height={40} className="rounded-[9px]" />
          <span className="text-left leading-none">
            <span className="block font-serif text-xl font-semibold tracking-[0.01em] text-cream-2">
              Flat Holm Gulls
            </span>
            <span className="mt-0.5 block text-[10.5px] uppercase tracking-[0.16em] text-mist">
              Flat Holm Ringing Group
            </span>
          </span>
        </Link>

        {inAdmin ? (
          <nav className="flex items-center gap-1 overflow-x-auto">
            {ADMIN_TABS.map((t) => (
              <NavLink
                key={t.id}
                to={`/admin/${t.id}`}
                className={({ isActive }) =>
                  `cursor-pointer whitespace-nowrap rounded-[9px] px-3 py-2 text-[14px] ${
                    isActive
                      ? 'bg-white/[0.09] font-semibold text-cream-2'
                      : 'font-medium text-[#8fb0b1] hover:text-cream-2'
                  }`
                }
              >
                {t.label}
              </NavLink>
            ))}
          </nav>
        ) : (
          <>
            <Link to="/" className={RECORD_BTN}>
              Record a sighting
            </Link>

            <Link to="/tracking" className={NAV_OUTLINE}>
              Tracking
            </Link>

            <Link to="/about" className={NAV_OUTLINE}>
              About
            </Link>

            <Link to="/news" className={`${NAV_OUTLINE} inline-flex items-center gap-2`}>
              News
              {showNewBadge && <span className={NEW_BADGE}>New</span>}
            </Link>

            <Link to="/statistics" className={`${NAV_OUTLINE} inline-flex items-center gap-2`}>
              Statistics
              {showNewBadge && <span className={NEW_BADGE}>New</span>}
            </Link>
          </>
        )}
      </div>

      {inAdmin ? (
        <div className="flex items-center gap-3.5">
          <Link to="/" className="cursor-pointer rounded-[9px] border border-white/20 px-3.5 py-2 text-[13px] text-[#cfe0e0]">
            Visit public site
          </Link>
          <NotificationBell />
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
          <Link to="/admin/overview" className={NAV_OUTLINE}>
            Admin
          </Link>
          <NotificationBell />
          <button onClick={onLogout} className={`${NAV_OUTLINE} flex items-center gap-2`}>
            <SignOutIcon />
            Logout
          </button>
        </nav>
      ) : (
        <nav className="flex items-center gap-2">
          <Link to="/login" className={NAV_OUTLINE}>
            Login
          </Link>
        </nav>
      )}
    </header>
  );
}
