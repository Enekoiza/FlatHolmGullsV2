import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { RegisterPage } from './RegisterPage';
import { SetPasswordPage } from './SetPasswordPage';
import { ForgotPasswordPage } from './ForgotPasswordPage';
import { LoginPage } from './LoginPage';
import * as api from '../services/api';

vi.mock('../services/api', async (importOriginal) => ({
  ...(await importOriginal<typeof api>()),
  register: vi.fn(),
  forgotPassword: vi.fn(),
  setPassword: vi.fn(),
}));
vi.mock('../components/PageMeta', () => ({ PageMeta: () => null }));

const renderAt = (element: React.ReactElement, path = '/') =>
  render(<MemoryRouter initialEntries={[path]}>{element}</MemoryRouter>);

beforeEach(() => vi.resetAllMocks());

describe('RegisterPage', () => {
  it('sends the details and asks the visitor to check their email', async () => {
    renderAt(<RegisterPage />);

    await userEvent.type(screen.getByLabelText(/first name/i), 'Ana');
    await userEvent.type(screen.getByLabelText(/surname/i), 'Bee');
    await userEvent.type(screen.getByLabelText(/email/i), 'ana@example.org');
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }));

    expect(api.register).toHaveBeenCalledWith({ firstName: 'Ana', surname: 'Bee', email: 'ana@example.org' });
    expect(await screen.findByRole('status')).toHaveTextContent(/check your email/i);
  });

  it('requires every field', async () => {
    renderAt(<RegisterPage />);

    await userEvent.click(screen.getByRole('button', { name: 'Create account' }));

    expect(screen.getByRole('alert')).toBeInTheDocument();
    expect(api.register).not.toHaveBeenCalled();
  });
});

describe('SetPasswordPage', () => {
  const fill = async (first: string, second: string) => {
    await userEvent.type(screen.getByLabelText(/^new password/i), first);
    await userEvent.type(screen.getByLabelText(/confirm password/i), second);
    await userEvent.click(screen.getByRole('button', { name: 'Save password' }));
  };

  it('saves the password with the token from the link and signs in', async () => {
    const onSignedIn = vi.fn();
    renderAt(<SetPasswordPage onSignedIn={onSignedIn} />, '/set-password#token=abc123');

    await fill('a long password', 'a long password');

    expect(api.setPassword).toHaveBeenCalledWith('abc123', 'a long password');
    expect(onSignedIn).toHaveBeenCalled();
  });

  it('does not send passwords that differ', async () => {
    renderAt(<SetPasswordPage onSignedIn={vi.fn()} />, '/set-password#token=abc123');

    await fill('a long password', 'another password');

    expect(screen.getByRole('alert')).toHaveTextContent(/do not match/i);
    expect(api.setPassword).not.toHaveBeenCalled();
  });

  it('does not send a password under 12 characters', async () => {
    renderAt(<SetPasswordPage onSignedIn={vi.fn()} />, '/set-password#token=abc123');

    await fill('short', 'short');

    expect(screen.getByRole('alert')).toHaveTextContent(/12 characters/i);
    expect(api.setPassword).not.toHaveBeenCalled();
  });

  it('offers a new link when the link has expired', async () => {
    vi.mocked(api.setPassword).mockRejectedValue(new api.ApiError('expired', 400, {}, 'invalid_token'));
    renderAt(<SetPasswordPage onSignedIn={vi.fn()} />, '/set-password#token=old');

    await fill('a long password', 'a long password');

    expect(await screen.findByRole('link', { name: /send me a new link/i })).toHaveAttribute(
      'href',
      '/forgot-password',
    );
  });
});

describe('ForgotPasswordPage', () => {
  it('answers the same way whether or not the account exists', async () => {
    renderAt(<ForgotPasswordPage />);

    await userEvent.type(screen.getByLabelText(/email/i), 'ana@example.org');
    await userEvent.click(screen.getByRole('button', { name: 'Send link' }));

    expect(api.forgotPassword).toHaveBeenCalledWith('ana@example.org');
    expect(await screen.findByRole('status')).toHaveTextContent(/if there is an account/i);
  });
});

describe('LoginPage', () => {
  const signIn = async () => {
    await userEvent.type(screen.getByLabelText('Email'), 'ana@example.org');
    await userEvent.type(screen.getByLabelText(/^password/i), 'a long password');
  };

  it('shows only the title and an Email label', () => {
    render(
      <MemoryRouter>
        <LoginPage onLogin={vi.fn()} sessionExpired={false} />
      </MemoryRouter>,
    );

    expect(screen.getByRole('heading', { level: 1, name: 'Sign in' })).toBeInTheDocument();
    expect(screen.getByLabelText('Email')).toBeInTheDocument();
    expect(screen.queryByText('Your account')).not.toBeInTheDocument();
    expect(screen.queryByText(/record sightings faster/i)).not.toBeInTheDocument();
  });

  it('passes on the choice to stay signed in', async () => {
    const onLogin = vi.fn().mockResolvedValue(undefined);
    renderAt(<LoginPage onLogin={onLogin} />);

    await signIn();
    await userEvent.click(screen.getByRole('checkbox', { name: /keep me signed in/i }));
    await userEvent.click(screen.getByRole('button', { name: 'Log in' }));

    expect(onLogin).toHaveBeenCalledWith('ana@example.org', 'a long password', true);
  });

  it('says when the account is banned', async () => {
    const onLogin = vi.fn().mockRejectedValue(new api.ApiError('Forbidden', 403, {}, 'account_banned'));
    renderAt(<LoginPage onLogin={onLogin} />);

    await signIn();
    await userEvent.click(screen.getByRole('button', { name: 'Log in' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/blocked/i);
  });

  it('links to registration and password recovery', () => {
    renderAt(<LoginPage onLogin={vi.fn()} />);

    expect(screen.getByRole('link', { name: 'Create an account' })).toHaveAttribute('href', '/register');
    expect(screen.getByRole('link', { name: /forgot/i })).toHaveAttribute('href', '/forgot-password');
  });
});
