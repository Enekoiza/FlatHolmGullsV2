import { useEffect, useState } from 'react';
import { Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom';
import type { RingColourOption } from './types';
import { defaultRingColours } from './data/ringColours';
import { Header } from './components/Header';
import { PublicLayout } from './routes/PublicLayout';
import { RecordRoute } from './routes/RecordRoute';
import { BirdRecordRoute } from './routes/BirdRecordRoute';
import { AdminRoute } from './routes/AdminRoute';
import { TrackingPage } from './pages/TrackingPage';
import { AboutPage } from './pages/AboutPage';
import { LoginPage } from './pages/LoginPage';
import * as api from './services/api';

function backgroundFor(pathname: string): string {
  if (pathname.startsWith('/tracking')) return '/backgrounds/fondo2.webp';
  if (pathname.startsWith('/about') || pathname.startsWith('/login')) return '/backgrounds/fondo3.webp';
  return '/backgrounds/fondo1.webp';
}

export function App() {
  const [signedIn, setSignedIn] = useState(() => api.isAuthenticated());
  const [sessionExpired, setSessionExpired] = useState(false);
  const [ringColours, setRingColours] = useState<RingColourOption[]>(defaultRingColours);
  const location = useLocation();
  const navigate = useNavigate();

  const enabledColours = ringColours.filter((c) => c.enabled).map((c) => c.name);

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
    api.recordVisit();
  }, []);

  useEffect(() => {
    api.setUnauthorizedHandler(() => {
      setSignedIn(false);
      setSessionExpired(true);
      navigate('/login');
    });
    return () => api.setUnauthorizedHandler(null);
  }, [navigate]);

  const toggleColour = async (name: string) => {
    const current = ringColours.find((c) => c.name === name);
    if (!current) return;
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
    }
  };

  const login = async (username: string, password: string) => {
    await api.login(username, password);
    setSignedIn(true);
    setSessionExpired(false);
    navigate('/admin/overview');
  };

  const logout = () => {
    api.clearToken();
    setSignedIn(false);
    navigate('/');
  };

  return (
    <div className="flex min-h-screen flex-col overflow-x-hidden bg-parchment font-sans text-ink">
      <Header signedIn={signedIn} onLogout={logout} />

      <div
        className="flex-1 bg-cover bg-fixed bg-center"
        style={{
          backgroundImage: `linear-gradient(rgba(244,240,230,0.3), rgba(244,240,230,0.45)), url('${backgroundFor(location.pathname)}')`,
        }}
      >
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/" element={<RecordRoute colours={enabledColours} />} />
            <Route path="/tracking" element={<TrackingPage />} />
            <Route path="/about" element={<AboutPage />} />
            <Route path="/login" element={<LoginPage onLogin={login} sessionExpired={sessionExpired} />} />
            <Route path="/bird/:ring" element={<BirdRecordRoute />} />
          </Route>

          <Route path="/admin" element={<Navigate to="/admin/overview" replace />} />
          <Route
            path="/admin/:tab"
            element={
              <AdminRoute signedIn={signedIn} ringColours={ringColours} onToggleColour={toggleColour} />
            }
          />

          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </div>

      <footer className="flex flex-wrap items-center gap-2 bg-navy px-[26px] py-[22px] text-[12.5px] text-mist">
        <span>Flat Holm Gulls · Bristol Channel seabird ringing scheme</span>
      </footer>
    </div>
  );
}
