import { useEffect, useState } from 'react';
import type { AdminTab, Gull, Page, RingColourOption } from './types';
import { seedGulls } from './data/seed';
import { defaultRingColours } from './data/ringColours';
import { Header } from './components/Header';
import { RecordPage } from './pages/RecordPage';
import type { SubmitPayload } from './pages/RecordPage';
import { TrackerPage } from './pages/TrackerPage';
import { AdminPage } from './pages/AdminPage';
import { ADMIN_TABS } from './data/adminTabs';
import { LoginPage } from './pages/LoginPage';
import { BirdRecordPage } from './pages/BirdRecordPage';
import { TrackingPage } from './pages/TrackingPage';
import { AboutPage } from './pages/AboutPage';
import * as api from './services/api';
import type { BirdRecordDto } from './services/api';

const PAGE_KEY = 'fhg_page';
const ADMIN_TAB_KEY = 'fhg_admintab';
const RESTORABLE_PAGES: Page[] = ['record', 'tracking', 'about', 'admin'];

function initialPage(): Page {
  const stored = localStorage.getItem(PAGE_KEY) as Page | null;
  if (stored && RESTORABLE_PAGES.includes(stored)) {
    if (stored === 'admin' && !api.isAuthenticated()) return 'record';
    return stored;
  }
  return 'record';
}

function initialAdminTab(): AdminTab {
  const stored = localStorage.getItem(ADMIN_TAB_KEY) as AdminTab | null;
  return stored && ADMIN_TABS.some((t) => t.id === stored) ? stored : 'overview';
}

const PAGE_BACKGROUND: Record<Page, string> = {
  record: '/backgrounds/fondo1.jpeg',
  bird: '/backgrounds/fondo1.jpeg',
  admin: '/backgrounds/fondo1.jpeg',
  tracker: '/backgrounds/fondo2.jpg',
  tracking: '/backgrounds/fondo2.jpg',
  about: '/backgrounds/fondo3.jpeg',
  login: '/backgrounds/fondo3.jpeg',
};

export function App() {
  const [gulls] = useState<Gull[]>(seedGulls);
  const [page, setPage] = useState<Page>(initialPage);
  const [adminTab, setAdminTab] = useState<AdminTab>(initialAdminTab);
  const [signedIn, setSignedIn] = useState(() => api.isAuthenticated());
  const [sessionExpired, setSessionExpired] = useState(false);
  const [activeRing, setActiveRing] = useState(seedGulls[0].ring);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [justAddedId, setJustAddedId] = useState<string | null>(null);
  const [trackedBird, setTrackedBird] = useState<BirdRecordDto | null>(null);
  const [newSpotId, setNewSpotId] = useState<number | null>(null);
  const [selectedSpotId, setSelectedSpotId] = useState<number | null>(null);
  const [ringColours, setRingColours] = useState<RingColourOption[]>(defaultRingColours);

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
      setPage('login');
    });
    return () => api.setUnauthorizedHandler(null);
  }, []);

  useEffect(() => {
    localStorage.setItem(PAGE_KEY, page);
  }, [page]);

  useEffect(() => {
    localStorage.setItem(ADMIN_TAB_KEY, adminTab);
  }, [adminTab]);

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

  const latestSightingId = (gull: Gull | undefined): string | null => {
    if (!gull || gull.sightings.length === 0) return null;
    return [...gull.sightings].sort((a, b) => b.date.localeCompare(a.date))[0].id;
  };

  const openTracker = (ring: string) => {
    const gull = gulls.find((g) => g.ring === ring);
    setActiveRing(ring);
    setSelectedId(latestSightingId(gull));
    setJustAddedId(null);
    setPage('tracker');
  };

  const openSighting = async (row: api.SightingRow) => {
    const lookup = await api.lookupBird(
      row.colourRingCode
        ? { colourRingCode: row.colourRingCode }
        : { metalRing: row.metalRing ?? '' },
    );
    const bird = lookup.birds[0];
    if (!bird) {
      throw new Error('Could not load the bird record for this sighting.');
    }
    setTrackedBird(bird);
    setNewSpotId(null);
    setSelectedSpotId(row.spotId);
    setPage('bird');
  };

  const openLogin = () => {
    setSessionExpired(false);
    setPage('login');
  };

  const openTracking = () => setPage('tracking');

  const openAbout = () => setPage('about');

  const login = async (username: string, password: string) => {
    await api.login(username, password);
    setSignedIn(true);
    setSessionExpired(false);
    setAdminTab('overview');
    setPage('admin');
  };

  const openAdmin = () => {
    if (signedIn) {
      setAdminTab('overview');
      setPage('admin');
    } else {
      setPage('login');
    }
  };

  const logout = () => {
    api.clearToken();
    setSignedIn(false);
    setPage('record');
  };

  const submitSighting = async ({ ring, colour, species, date, status, observer, email, notes, photo, sighting }: SubmitPayload) => {
    const result = await api.submitSighting({
      ring,
      colour,
      species,
      date,
      status,
      lat: sighting.lat,
      lon: sighting.lon,
      observer,
      email,
      notes,
      photo,
    });

    const lookup = await api.lookupBird({ metalRing: result.metalRing });
    const bird = lookup.birds[0];
    if (!bird) {
      throw new Error('The sighting was saved but the bird record could not be loaded.');
    }
    setTrackedBird(bird);
    setNewSpotId(result.spotId);
    setSelectedSpotId(null);
    setPage('bird');
  };

  const pageBackground = PAGE_BACKGROUND[page];

  return (
    <div className="flex min-h-screen flex-col overflow-x-hidden bg-parchment font-sans text-ink">
      <Header
        page={page}
        signedIn={signedIn}
        adminTab={adminTab}
        onAdminTab={setAdminTab}
        onRecord={() => setPage('record')}
        onTracking={openTracking}
        onAbout={openAbout}
        onAdmin={openAdmin}
        onLogin={openLogin}
        onLogout={logout}
      />

      <div
        className="flex-1 bg-cover bg-fixed bg-center"
        style={
          pageBackground
            ? {
                backgroundImage: `linear-gradient(rgba(244,240,230,0.3), rgba(244,240,230,0.45)), url('${pageBackground}')`,
              }
            : undefined
        }
      >
        {page === 'admin' && signedIn ? (
          <AdminPage
            tab={adminTab}
            onOpenSighting={openSighting}
            ringColours={ringColours}
            onToggleColour={toggleColour}
          />
        ) : (
          <main className="mx-auto max-w-[1320px] px-[22px] pb-12 pt-[26px]">
            {page === 'login' && !signedIn ? (
              <LoginPage onLogin={login} sessionExpired={sessionExpired} />
            ) : page === 'tracking' ? (
              <TrackingPage />
            ) : page === 'about' ? (
              <AboutPage />
            ) : page === 'bird' && trackedBird ? (
              <BirdRecordPage record={trackedBird} newSpotId={newSpotId} selectedSpotId={selectedSpotId} />
            ) : page === 'tracker' ? (
              <TrackerPage
                gulls={gulls}
                activeRing={activeRing}
                selectedId={selectedId}
                justAddedId={justAddedId}
                onSelectGull={openTracker}
                onSelectSighting={setSelectedId}
              />
            ) : (
              <RecordPage onSubmit={submitSighting} colours={enabledColours} />
            )}
          </main>
        )}
      </div>

      <footer className="flex flex-wrap items-center gap-2 bg-navy px-[26px] py-[22px] text-[12.5px] text-mist">
        <span>Flat Holm Gulls · Bristol Channel seabird ringing scheme</span>
      </footer>
    </div>
  );
}
