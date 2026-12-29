import { useEffect, useRef, useState } from 'react';
import { Link, NavLink, useLocation } from 'react-router-dom';
import { ADMIN_TABS } from '../data/adminTabs';
import { NotificationBell } from './NotificationBell';
import type { Role } from '../services/api';
import { CloseIcon, MenuIcon, SignOutIcon } from './icons';

interface HeaderProps {
  role: Role | null;
  onLogout: () => void;
}

const NAV_OUTLINE =
  'cursor-pointer rounded-[9px] border border-white/20 px-[15px] py-[9px] text-[14px] font-medium text-[#cfe0e0]';
const RECORD_BTN =
  'cursor-pointer rounded-[9px] border border-rust bg-rust px-[18px] py-2.5 text-[14px] font-semibold text-white shadow-[0_3px_10px_rgba(216,69,42,0.32)]';

// Matches Tailwind's default `lg` breakpoint; keep in sync with the `lg:` classes below.
const DESKTOP_QUERY = '(min-width: 64rem)';

export function Header({ role, onLogout }: HeaderProps) {
  const signedIn = role !== null;
  const isAdmin = role === 'admin';
  const location = useLocation();
  const [menuOpen, setMenuOpen] = useState(false);
  const [menuLocationKey, setMenuLocationKey] = useState(location.key);
  const menuRef = useRef<HTMLDivElement>(null);
  const menuButtonRef = useRef<HTMLButtonElement>(null);
  const inAdmin = isAdmin && location.pathname.startsWith('/admin');
  const logoutButton = (
    <button onClick={onLogout} className={`${NAV_OUTLINE} flex items-center justify-center gap-2`}>
      <SignOutIcon />
      Logout
    </button>
  );

  // Any navigation, including browser Back/Forward, closes the menu. Adjusted during render so
  // the new page is never painted with the menu still open over it.
  if (menuLocationKey !== location.key) {
    setMenuLocationKey(location.key);
    setMenuOpen(false);
  }

  useEffect(() => {
    if (!menuOpen) return;
    const desktop = window.matchMedia(DESKTOP_QUERY);
    const onBreakpointChange = (e: MediaQueryListEvent) => {
      if (e.matches) setMenuOpen(false);
    };
    // Escape counts only when focus is in the menu, on its button or nowhere. Focus elsewhere
    // means the key belongs to something else, such as a dialog; a native <dialog> acts on
    // Escape only after keydown, so defaultPrevented alone cannot tell.
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || e.defaultPrevented) return;
      const active = document.activeElement;
      const forMenu =
        !active ||
        active === document.body ||
        menuRef.current?.contains(active) ||
        menuButtonRef.current?.contains(active);
      if (!forMenu) return;
      setMenuOpen(false);
      menuButtonRef.current?.focus();
    };
    const closeIfOutside = (target: EventTarget | null) => {
      const node = target as Node;
      if (!menuRef.current?.contains(node) && !menuButtonRef.current?.contains(node)) setMenuOpen(false);
    };
    const onPointerDown = (e: PointerEvent) => closeIfOutside(e.target);
    // Activating a control with Enter or Space fires a click with detail 0 and no pointerdown before it.
    const onKeyboardClick = (e: MouseEvent) => {
      if (e.detail === 0) closeIfOutside(e.target);
    };
    desktop.addEventListener('change', onBreakpointChange);
    document.addEventListener('keydown', onKeyDown);
    document.addEventListener('pointerdown', onPointerDown);
    document.addEventListener('click', onKeyboardClick);
    return () => {
      desktop.removeEventListener('change', onBreakpointChange);
      document.removeEventListener('keydown', onKeyDown);
      document.removeEventListener('pointerdown', onPointerDown);
      document.removeEventListener('click', onKeyboardClick);
    };
  }, [menuOpen]);

  return (
    <header className="sticky top-0 z-[1200] flex items-center gap-x-2 border-b border-white/10 bg-navy px-4 py-[13px] shadow-[0_2px_18px_rgba(6,20,26,0.25)] sm:px-6 lg:gap-x-4">
      <Link to="/" className="mr-auto flex min-w-0 cursor-pointer items-center gap-3 bg-transparent lg:mr-0 lg:flex-none">
        <img src="/header-logo.webp" alt="" width={40} height={40} className="rounded-[9px]" />
        <span className="min-w-0 text-left leading-none">
          <span className="block truncate font-serif text-xl font-semibold tracking-[0.01em] text-cream-2">
            Flat Holm Gulls
          </span>
          <span className="mt-0.5 block truncate text-[10.5px] uppercase tracking-[0.16em] text-mist">
            Flat Holm Ringing Group
          </span>
        </span>
      </Link>

      <button
        ref={menuButtonRef}
        type="button"
        onClick={() => setMenuOpen((open) => !open)}
        aria-label="Menu"
        aria-expanded={menuOpen}
        aria-controls="header-menu"
        className="flex flex-none cursor-pointer items-center rounded-[9px] border border-white/20 px-[12px] py-[8px] text-[#cfe0e0] lg:hidden"
      >
        {menuOpen ? <CloseIcon /> : <MenuIcon />}
      </button>

      <div
        ref={menuRef}
        id="header-menu"
        onClick={(e) => {
          if ((e.target as Element).closest('a, button')) setMenuOpen(false);
        }}
        className={`${menuOpen ? 'flex' : 'hidden'} absolute inset-x-0 top-full max-h-[calc(100dvh-100%)] flex-col gap-3 overflow-y-auto border-b border-white/10 bg-navy px-4 py-4 shadow-[0_12px_18px_rgba(6,20,26,0.25)] sm:px-6 lg:static lg:flex lg:max-h-none lg:min-w-0 lg:flex-1 lg:flex-row lg:flex-wrap lg:items-center lg:justify-between lg:gap-x-4 lg:overflow-visible lg:border-b-0 lg:p-0 lg:shadow-none`}
      >
        {inAdmin ? (
          <>
            <nav className="flex flex-col gap-1 lg:min-w-0 lg:flex-row lg:flex-wrap lg:items-center">
              {ADMIN_TABS.map((t) => (
                <NavLink
                  key={t.id}
                  to={`/admin/${t.id}`}
                  className={({ isActive }) =>
                    `cursor-pointer whitespace-nowrap rounded-[9px] px-3 py-2 text-[14px] lg:px-2.5 ${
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
            <div className="flex flex-col gap-3 text-center lg:flex-row lg:items-center lg:gap-3.5">
              <Link to="/" className="cursor-pointer rounded-[9px] border border-white/20 px-3.5 py-2 text-[13px] text-[#cfe0e0]">
                Visit public site
              </Link>
              {logoutButton}
            </div>
          </>
        ) : (
          <>
            <nav
              aria-label="Main"
              className="flex flex-col gap-3 text-center lg:flex-row lg:flex-wrap lg:items-center lg:gap-x-4 lg:gap-y-2"
            >
              <Link to="/" className={RECORD_BTN}>
                Record a sighting
              </Link>

              <Link to="/tracking" className={NAV_OUTLINE}>
                Tracking
              </Link>

              <Link to="/about" className={NAV_OUTLINE}>
                About
              </Link>

              <Link to="/news" className={NAV_OUTLINE}>
                News
              </Link>

              <Link to="/statistics" className={NAV_OUTLINE}>
                Statistics
              </Link>

              {role === 'user' && (
                <Link to="/history" className={NAV_OUTLINE}>
                  History
                </Link>
              )}
            </nav>

            {signedIn ? (
              <nav aria-label="Account" className="flex flex-col gap-3 text-center lg:flex-row lg:items-center lg:gap-2">
                {isAdmin && (
                  <Link to="/admin/overview" className={NAV_OUTLINE}>
                    Admin
                  </Link>
                )}
                {role === 'user' && (
                  <Link to="/account" className={NAV_OUTLINE}>
                    My account
                  </Link>
                )}
                {logoutButton}
              </nav>
            ) : (
              <nav aria-label="Account" className="flex flex-col text-center lg:flex-row lg:items-center">
                <Link to="/login" className={NAV_OUTLINE}>
                  Login
                </Link>
              </nav>
            )}
          </>
        )}
      </div>

      {isAdmin && <NotificationBell />}
    </header>
  );
}
