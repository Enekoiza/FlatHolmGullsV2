export type Status = 'Verified' | 'Pending';

export type LifeStatus = 'Alive' | 'Dead';

export type Species =
  | 'Lesser Black-backed Gull'
  | 'Herring Gull'
  | 'Great Black-backed Gull';

export interface Sighting {
  id: string;
  date: string; // ISO yyyy-mm-dd
  time: string;
  location: string;
  lat: number;
  lon: number;
  observer: string;
  email: string;
  note: string;
  status: Status;
}

export interface Gull {
  ring: string;
  metal: string;
  species: Species;
  ringed: string; // ISO yyyy-mm-dd
  sightings: Sighting[];
}

/** A sighting flattened with its parent gull's ring + species. */
export interface FlatSighting extends Sighting {
  ring: string;
  species: Species;
}

export type AdminTab =
  | 'overview'
  | 'sightings'
  | 'gallery'
  | 'observers'
  | 'subscribers'
  | 'visitors'
  | 'import'
  | 'export'
  | 'data-manipulation'
  | 'configuration';

export interface RingColourOption {
  name: string;
  enabled: boolean;
}

/** The bird that "Add another sighting of this bird" carries into a fresh form. Travels in router state, which the browser keeps in its history, so it must never hold the observer's name or email (those are handed over in memory by services/carried-observer). */
export interface RepeatSighting {
  ring: string;
  colour: string;
  species: Species;
}

export interface SightingForm {
  ring: string;
  colour: string;
  species: Species;
  date: string;
  lat: string;
  lon: string;
  observer: string;
  email: string;
  notes: string;
  status: LifeStatus;
  notifyOnFutureSightings: boolean;
}
