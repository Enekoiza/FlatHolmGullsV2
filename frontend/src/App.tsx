import { lazy, startTransition, Suspense, useEffect, useMemo, useRef, useState } from 'react';
import {
  Link,
  Navigate,
  NavigationType,
  Route,
  Routes,
  useLocation,
  useNavigate,
  useNavigationType,
} from 'react-router-dom';
import type { RingColourOption } from './types';
import { defaultRingColours } from './data/ringColours';
import { Header } from './components/Header';
import { ErrorBoundary } from './components/ErrorBoundary';
import { Skeleton } from './components/Skeleton';
import { PublicLayout } from './routes/PublicLayout';
import * as api from './services/api';
import { markAccountIntroSeen } from './services/account-intro';

// Code-split every route: without this, a visitor landing on /login or /about downloaded the
// admin panel, the import/export UI and the whole Leaflet map stack in the single entry bundle.
const RecordRoute = lazy(() => import('./routes/RecordRoute').then((m) => ({ default: m.RecordRoute })));
const BirdRecordRoute = lazy(() => import('./routes/BirdRecordRoute').then((m) => ({ default: m.BirdRecordRoute })));
const SubmittedRoute = lazy(() =>
  import('./routes/SubmittedRoute').then((m) => ({ default: m.SubmittedRoute })),
);
const AdminRoute = lazy(() => import('./routes/AdminRoute').then((m) => ({ default: m.AdminRoute })));
const TrackingPage = lazy(() => import('./pages/TrackingPage').then((m) => ({ default: m.TrackingPage })));
const AboutPage = lazy(() => import('./pages/AboutPage').then((m) => ({ default: m.AboutPage })));
const LoginPage = lazy(() => import('./pages/LoginPage').then((m) => ({ default: m.LoginPage })));
const RegisterPage = lazy(() => import('./pages/RegisterPage').then((m) => ({ default: m.RegisterPage })));
const ForgotPasswordPage = lazy(() =>
  import('./pages/ForgotPasswordPage').then((m) => ({ default: m.ForgotPasswordPage })),
);
const SetPasswordPage = lazy(() =>
  import('./pages/SetPasswordPage').then((m) => ({ default: m.SetPasswordPage })),
);
const HistoryPage = lazy(() => import('./pages/HistoryPage').then((m) => ({ default: m.HistoryPage })));
const MyAccountPage = lazy(() => import('./pages/MyAccountPage').then((m) => ({ default: m.MyAccountPage })));
const PrivacyRoute = lazy(() => import('./routes/PrivacyRoute').then((m) => ({ default: m.PrivacyRoute })));
const SupportRoute = lazy(() => import('./routes/SupportRoute').then((m) => ({ default: m.SupportRoute })));
const UnsubscribeRoute = lazy(() =>
  import('./routes/UnsubscribeRoute').then((m) => ({ default: m.UnsubscribeRoute })),
);
const StatisticsPage = lazy(() =>
  import('./pages/StatisticsPage').then((m) => ({ default: m.StatisticsPage })),
);
const NewsPage = lazy(() => import('./pages/NewsPage').then((m) => ({ default: m.NewsPage })));
const NotFoundPage = lazy(() => import('./pages/NotFoundPage').then((m) => ({ default: m.NotFoundPage })));

function RouteFallback() {
  // Sits outside PublicLayout, so it repeats that layout's width and padding.
  return <Skeleton variant="page" className="mx-auto max-w-[1320px] px-[22px] pb-12 pt-[26px]" />;
}

function backgroundFor(pathname: string): string {
  if (pathname.startsWith('/tracking')) return '/backgrounds/fondo2.webp';
  if (
    pathname.startsWith('/about') ||
    pathname.startsWith('/login') ||
    pathname.startsWith('/register') ||
    pathname.startsWith('/forgot-password') ||
    pathname.startsWith('/set-password') ||
    pathname.startsWith('/history') ||
    pathname.startsWith('/account') ||
    pathname.startsWith('/statistics') ||
    pathname.startsWith('/news')
  )
    return '/backgrounds/fondo3.webp';
  return '/backgrounds/fondo1.webp';
}

export function App() {
  const [role, setRole] = useState(() => api.getSessionRole());
  const isAdmin = role === 'admin';
  const [sessionExpired, setSessionExpired] = useState(false);
  const [ringColours, setRingColours] = useState<RingColourOption[]>(defaultRingColours);
  const location = useLocation();
  const navigate = useNavigate();
  const navigationType = useNavigationType();

  const enabledColours = useMemo(
    () => ringColours.filter((c) => c.enabled).map((c) => c.name),
    [ringColours],
  );

  useEffect(() => {
    let active = true;
    api
      .getRingColours()
      .then((colours) => {
        if (active && colours.length > 0) {
          setRingColours(colours.map((c) => ({ name: c.name, enabled: c.enabled })));
        }
      })
      .catch(() => {});
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    void api.recordVisit();
  }, []);

  // Plain <Routes>/<Route> (not a data router) has no built-in scroll restoration — without
  // this, navigating to a new page keeps whatever scroll offset the previous page left behind,
  // landing the visitor mid-page instead of at the top of the one they just opened. Skipped on
  // POP (browser Back/Forward) so the browser's own scroll-position restoration for that
  // navigation isn't overwritten — e.g. Back from a bird record to a long list should return to
  // where the visitor left off, not jump to the top.
  useEffect(() => {
    if (navigationType !== NavigationType.Pop) {
      window.scrollTo(0, 0);
    }
  }, [location.pathname, navigationType]);

  useEffect(() => {
    api.setUnauthorizedHandler(() => {
      setRole(null);
      // No navigation: private routes redirect to /login by themselves, public pages stay put.
      setSessionExpired(true);
    });
    return () => api.setUnauthorizedHandler(null);
  }, []);

  useEffect(() => {
    api.setSessionChangeHandler(() => setRole(api.getSessionRole()));
    return () => api.setSessionChangeHandler(null);
  }, []);

  // Administrators are left to the next 401: ending their session in the background would
  // redirect them out of an unsaved edit.
  useEffect(() => {
    if (role !== 'admin') api.endExpiredSession();
  });

  useEffect(() => {
    if (role !== 'user') return;
    const timer = setInterval(api.endExpiredSession, 30_000);
    document.addEventListener('visibilitychange', api.endExpiredSession);
    return () => {
      clearInterval(timer);
      document.removeEventListener('visibilitychange', api.endExpiredSession);
    };
  }, [role]);

  // Someone who has signed in here needs no introduction to accounts, after logging out either.
  useEffect(() => {
    if (role !== null) markAccountIntroSeen();
  }, [role]);

  // Only an ordinary account is known to the form; the administrator records as anyone else does.
  const session = role === 'user' ? api.getSession() : null;
  const reporter = session?.email
    ? { firstName: session.firstName ?? '', surname: session.surname ?? '', email: session.email }
    : null;

  const pendingColoursRef = useRef<Set<string>>(new Set());

  const toggleColour = async (name: string) => {
    // Guard per colour so a rapid double-toggle can't fire two overlapping PUTs for the same
    // row — if the first fails after the second already succeeded, its rollback would otherwise
    // leave the UI showing the opposite of the server's actual state.
    if (pendingColoursRef.current.has(name)) return;
    const current = ringColours.find((c) => c.name === name);
    if (!current) return;
    pendingColoursRef.current.add(name);
    const nextEnabled = !current.enabled;
    setRingColours((prev) =>
      prev.map((c) => (c.name === name ? { ...c, enabled: nextEnabled } : c)),
    );
    try {
      await api.updateRingColour(name, nextEnabled);
    } catch {
      setRingColours((prev) =>
        prev.map((c) => (c.name === name ? { ...c, enabled: current.enabled } : c)),
      );
    } finally {
      pendingColoursRef.current.delete(name);
    }
  };

  const startSession = () => {
    const signedInRole = api.getSessionRole();
    setRole(signedInRole);
    setSessionExpired(false);
    void navigate(signedInRole === 'admin' ? '/admin/overview' : '/');
  };

  const login = async (username: string, password: string, keepSignedIn: boolean) => {
    await api.login(username, password, keepSignedIn);
    startSession();
  };

  // The router navigates in a transition. The role has to change in the same one, or a private
  // page sees it go first and redirects to /login instead.
  const leaveAccount = () => {
    startTransition(() => {
      void navigate('/');
      setRole(null);
    });
  };

  // Logging out empties the record form, so the account's details are not left in its fields.
  const [logouts, setLogouts] = useState(0);
  const logout = () => {
    setLogouts((count) => count + 1);
    api.clearToken();
    leaveAccount();
  };

  return (
    <div className="flex min-h-screen flex-col overflow-x-hidden bg-parchment font-sans text-ink">
      <Header role={role} onLogout={logout} />

      <div
        className="flex-1 bg-cover bg-fixed bg-center"
        style={{
          backgroundImage: `linear-gradient(rgba(244,240,230,0.3), rgba(244,240,230,0.45)), url('${backgroundFor(location.pathname)}')`,
        }}
      >
        {/* Keyed on the path so navigating away from a page that crashed remounts the boundary
            and clears its error state, instead of requiring a full page reload to recover. */}
        <ErrorBoundary key={`${location.pathname}${location.search}`}>
        <Suspense fallback={<RouteFallback />}>
          <Routes>
            <Route element={<PublicLayout />}>
              <Route
                path="/"
                element={<RecordRoute key={logouts} colours={enabledColours} account={reporter} offerAccount={role === null} />}
              />
              <Route path="/submitted" element={<SubmittedRoute />} />
              <Route path="/tracking" element={<TrackingPage />} />
              <Route path="/about" element={<AboutPage />} />
              <Route path="/statistics" element={<StatisticsPage />} />
              <Route path="/news" element={<NewsPage signedIn={isAdmin} />} />
              <Route path="/login" element={<LoginPage onLogin={login} sessionExpired={sessionExpired} />} />
              <Route path="/register" element={<RegisterPage />} />
              <Route path="/forgot-password" element={<ForgotPasswordPage />} />
              <Route path="/set-password" element={<SetPasswordPage onSignedIn={startSession} />} />
              <Route path="/history" element={role === 'user' ? <HistoryPage /> : <Navigate to="/login" replace />} />
              <Route
                path="/account"
                element={
                  role === 'user' ? <MyAccountPage onDeleted={leaveAccount} /> : <Navigate to="/login" replace />
                }
              />
              <Route path="/bird/:ring" element={<BirdRecordRoute />} />
              <Route path="/privacy" element={<PrivacyRoute />} />
              <Route path="/support" element={<SupportRoute />} />
              <Route path="/unsubscribe/:token" element={<UnsubscribeRoute />} />
              <Route path="*" element={<NotFoundPage />} />
            </Route>

            <Route path="/admin" element={<Navigate to="/admin/overview" replace />} />
            <Route
              path="/admin/:tab"
              element={
                // Checked here, before the lazy AdminRoute import, rather than only inside that
                // chunk — otherwise an unauthenticated visitor's browser downloads the entire
                // admin bundle (AdminPage, the Leaflet map stack, the gallery, every admin
                // sub-UI) purely to be told to go to /login.
                isAdmin ? (
                  <AdminRoute signedIn={isAdmin} ringColours={ringColours} onToggleColour={(name) => void toggleColour(name)} />
                ) : (
                  <Navigate to={role ? '/' : '/login'} replace />
                )
              }
            />
          </Routes>
        </Suspense>
        </ErrorBoundary>
      </div>

      <footer className="flex flex-wrap items-center gap-2 bg-navy px-[26px] py-[22px] text-[12.5px] text-mist">
        <span>Flat Holm Gulls · Flat Holm Ringing Group</span>
        <Link to="/privacy" className="text-mist hover:text-cream-2">
          Privacy
        </Link>
        <Link to="/support" className="text-mist hover:text-cream-2">
          Support
        </Link>
        <a href="mailto:enizamartin@gmail.com" className="ml-auto text-mist hover:text-cream-2">
          Developed by Eneko (enizamartin@gmail.com)
        </a>
      </footer>
    </div>
  );
}
