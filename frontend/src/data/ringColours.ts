import type { RingColourOption } from '../types';

export const defaultRingColours: RingColourOption[] = [
  { name: 'White', enabled: true },
  { name: 'Yellow', enabled: true },
  { name: 'Orange', enabled: true },
  { name: 'Red', enabled: true },
  { name: 'Green', enabled: true },
  { name: 'Blue', enabled: true },
  { name: 'Black', enabled: true },
  { name: 'Lime Green', enabled: true },
];

// Curated tones for the parchment-toned admin/tracking UI — e.g. White is off-white (#f4f2ec),
// not pure CSS white, which would be invisible on the white swatch background.
const CURATED_RING_COLOUR_HEX: Record<string, string> = {
  White: '#f4f2ec',
  Yellow: '#e8c020',
  Orange: '#e0771f',
  Red: '#cf3b2c',
  Green: '#2f8f4e',
  Blue: '#2f6f9f',
  Black: '#222222',
  'Lime Green': '#7fbf3f',
};

/**
 * Resolves a ring colour name to a swatch hex value. Ring colours can be added directly in the
 * database with no code change, so a name with no curated entry above falls back to the
 * matching CSS colour name (e.g. "Lime Green" -> "limegreen") before giving up to grey.
 */
export function ringColourHex(name: string): string {
  const curated = CURATED_RING_COLOUR_HEX[name];
  if (curated) return curated;

  const cssName = name.trim().toLowerCase().replace(/\s+/g, '');
  if (cssName && CSS.supports('color', cssName)) return cssName;

  return '#999999';
}
