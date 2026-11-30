import { describe, expect, it } from 'vitest';
import { BATCH_GUIDE_STEPS } from './batch-guide-steps';

// Only the file names are needed, so nothing is imported from the public folder.
const publicImages = Object.keys(import.meta.glob('/public/guide/batch/*.webp')).map((path) =>
  path.replace('/public', ''),
);

describe('batch guide steps', () => {
  it('every step has a desktop and a mobile image in public and a description', () => {
    for (const step of BATCH_GUIDE_STEPS) {
      expect(publicImages).toContain(step.image);
      expect(publicImages).toContain(step.desktopImage);
      expect(step.alt.trim()).not.toBe('');
    }
  });

  it('explains that red gulls block saving until corrected or removed', () => {
    const results = BATCH_GUIDE_STEPS[BATCH_GUIDE_STEPS.length - 1];

    expect(results.text).toMatch(/green/i);
    expect(results.text).toMatch(/red/i);
    expect(results.text).toMatch(/correct or remove them before saving again/i);
    expect(results.text).toMatch(/summary/i);
  });
});
