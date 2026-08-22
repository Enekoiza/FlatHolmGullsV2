import { describe, expect, it } from 'vitest';
import { render } from '@testing-library/react';
import { PageMeta } from './PageMeta';

// Two separate renders of a component that hoists tags into <head> — this only passes if
// Testing Library's automatic cleanup actually ran between them (see src/vitest.setup.ts);
// without it, React 19's head-hoisting would leave the first render's <title> reconciled
// against the second's mount rather than a clean one, and stale <meta> tags would accumulate.
describe('PageMeta', () => {
  it('sets the document title', () => {
    render(<PageMeta title="About" path="/about" />);
    expect(document.title).toBe('About · Flat Holm Gulls');
  });

  it('sets a different title on a second render', () => {
    render(<PageMeta title="News" path="/news" />);
    expect(document.title).toBe('News · Flat Holm Gulls');
  });

  it('renders a noindex meta tag only when requested', () => {
    render(<PageMeta title="Admin" path="/admin" noindex />);
    // toBeInTheDocument() is a jest-dom matcher — this line only type-checks if the module
    // augmentation from '@testing-library/jest-dom/vitest' is visible to this file's TS program.
    expect(document.head.querySelector('meta[name="robots"]')).toBeInTheDocument();
    expect(document.head.querySelector('meta[name="description"]')).not.toBeInTheDocument();
  });
});
