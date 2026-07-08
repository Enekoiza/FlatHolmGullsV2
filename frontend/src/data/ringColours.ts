import type { RingColourOption } from '../types';

export const defaultRingColours: RingColourOption[] = [
  { name: 'White', enabled: true },
  { name: 'Yellow', enabled: true },
  { name: 'Orange', enabled: true },
  { name: 'Red', enabled: true },
  { name: 'Green', enabled: true },
  { name: 'Blue', enabled: true },
  { name: 'Black', enabled: true },
];

export const RING_COLOUR_HEX: Record<string, string> = {
  White: '#f4f2ec',
  Yellow: '#e8c020',
  Orange: '#e0771f',
  Red: '#cf3b2c',
  Green: '#2f8f4e',
  Blue: '#2f6f9f',
  Black: '#222222',
};
