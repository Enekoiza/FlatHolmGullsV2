import { Navigate, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { ADMIN_TABS } from '../data/adminTabs';
import { AdminPage } from '../pages/AdminPage';
import { PageMeta } from '../components/PageMeta';
import type { AdminTab, RingColourOption } from '../types';
import type { SightingRef } from '../services/api';

interface AdminRouteProps {
  signedIn: boolean;
  ringColours: RingColourOption[];
  onToggleColour: (name: string) => void;
}

export function AdminRoute({ signedIn, ringColours, onToggleColour }: AdminRouteProps) {
  const { tab } = useParams();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();

  if (!signedIn) {
    return <Navigate to="/login" replace />;
  }

  const validTab: AdminTab = ADMIN_TABS.some((t) => t.id === tab) ? (tab as AdminTab) : 'overview';
  if (tab !== validTab) {
    return <Navigate to={`/admin/${validTab}`} replace />;
  }

  const onOpenSighting = (row: SightingRef) => {
    // Prefer the metal ring: it's unique, whereas a colour ring code can be reused across
    // birds over time, which would silently navigate to the wrong bird's record.
    const ringParam = row.metalRing ?? row.colourRingCode ?? row.ring ?? '';
    if (!ringParam) return;
    void navigate(`/bird/${encodeURIComponent(ringParam)}`, { state: { selectedSpotId: row.spotId } });
  };

  return (
    <>
      <PageMeta title={`Admin · ${validTab}`} path={`/admin/${validTab}`} noindex />
      <AdminPage
        tab={validTab}
        onOpenSighting={onOpenSighting}
        ringColours={ringColours}
        onToggleColour={onToggleColour}
        sightingsUserId={searchParams.get('userId') ?? undefined}
      />
    </>
  );
}
