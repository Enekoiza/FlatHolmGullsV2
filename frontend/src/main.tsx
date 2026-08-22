import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import 'leaflet/dist/leaflet.css';
import './index.css';
import { App } from './App.tsx';
import { ErrorBoundary } from './components/ErrorBoundary.tsx';

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    {/* A second, outer boundary: the one inside App only wraps the route tree, so a throw in
        Header/NotificationBell or the background-image wrapper would otherwise still blank the
        whole app. This one can't reset itself on navigation (it's outside the router's data),
        but its "Reload page" action still recovers it. */}
    <ErrorBoundary>
      <BrowserRouter>
        <App />
      </BrowserRouter>
    </ErrorBoundary>
  </StrictMode>,
);
