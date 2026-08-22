import { Component } from 'react';
import type { ErrorInfo, ReactNode } from 'react';

interface Props {
  children: ReactNode;
}

interface State {
  error: Error | null;
}

// Suspense only catches thrown promises (lazy-loading) — a render-time throw anywhere in the
// route tree (e.g. a null-deref on a malformed API response) otherwise propagates all the way to
// the React root and blanks the entire app with no recovery UI. class components are still the
// only way to catch this; there is no hooks equivalent.
export class ErrorBoundary extends Component<Props, State> {
  state: State = { error: null };

  static getDerivedStateFromError(error: Error): State {
    return { error };
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error('Unhandled error in route tree:', error, info.componentStack);
  }

  render() {
    if (this.state.error) {
      return (
        <div className="mx-auto flex max-w-[440px] flex-col items-center pt-6 text-center">
          <h1 className="m-0 font-serif text-[28px] font-semibold text-ink">Something went wrong</h1>
          <p className="mt-2 text-[15px] text-slate">
            An unexpected error occurred. Reloading the page usually fixes this.
          </p>
          <button
            type="button"
            onClick={() => window.location.reload()}
            className="mt-6 cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)]"
          >
            Reload page
          </button>
        </div>
      );
    }

    return this.props.children;
  }
}
