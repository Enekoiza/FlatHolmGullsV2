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
        // This renders outside PublicLayout (which normally supplies the page's horizontal
        // padding and <main> landmark), since the crash it's catching could be inside
        // PublicLayout itself — so both are supplied here directly instead.
        <main
          role="alert"
          className="mx-auto flex max-w-[440px] flex-col items-center px-[22px] pt-6 text-center"
        >
          <h1 className="m-0 font-serif text-[28px] font-semibold text-ink">Something went wrong</h1>
          <p className="mt-2 text-[15px] text-slate">
            An unexpected error occurred. Reloading the page usually fixes this.
          </p>
          <div className="mt-6 flex flex-wrap items-center justify-center gap-4">
            <button
              type="button"
              onClick={() => window.location.reload()}
              className="cursor-pointer rounded-[11px] border border-rust bg-rust px-6 py-[13px] text-[15px] font-semibold text-white shadow-[0_4px_12px_rgba(216,69,42,0.28)]"
            >
              Reload page
            </button>
            <a href="/" className="text-[14px] font-semibold text-teal underline">
              Back to home
            </a>
          </div>
        </main>
      );
    }

    return this.props.children;
  }
}
