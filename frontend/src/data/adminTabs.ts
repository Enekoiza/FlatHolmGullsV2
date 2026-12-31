import type { AdminTab } from '../types';

export const ADMIN_TABS: { id: AdminTab; label: string }[] = [
  { id: 'overview', label: 'Overview' },
  { id: 'sightings', label: 'Sightings' },
  { id: 'gallery', label: 'Gallery' },
  { id: 'observers', label: 'Observers' },
  { id: 'users', label: 'Users' },
  { id: 'subscribers', label: 'Subscribers' },
  { id: 'visitors', label: 'Visitors' },
  { id: 'import', label: 'Import' },
  { id: 'export', label: 'Export' },
  { id: 'data-manipulation', label: 'Data Manipulation' },
  { id: 'configuration', label: 'Configuration' },
];
