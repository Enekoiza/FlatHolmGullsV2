import { afterEach } from 'vitest';
import { cleanup } from '@testing-library/react';
import '@testing-library/jest-dom/vitest';

// Testing Library's own auto-cleanup only registers when vitest's `globals` option is enabled
// (it gates on a global `afterEach` existing) — this project imports test functions explicitly
// instead, so without this, jsdom's one-document-per-file behaviour would let renders from
// earlier tests in the same file accumulate in the DOM and break queries like
// `getByRole` ("found multiple elements") in any file with more than one render() call.
afterEach(cleanup);
