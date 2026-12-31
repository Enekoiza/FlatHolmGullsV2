import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { AccountIntroModal } from './AccountIntroModal';

function renderModal() {
  const onClose = vi.fn();
  render(
    <MemoryRouter>
      <Routes>
        <Route path="/" element={<AccountIntroModal onClose={onClose} />} />
        <Route path="/register" element={<h1>Registration page</h1>} />
      </Routes>
    </MemoryRouter>,
  );
  return onClose;
}

describe('AccountIntroModal', () => {
  it('explains the benefits and that an account is optional', () => {
    renderModal();

    const dialog = screen.getByRole('dialog', { name: 'New: create a free account' });
    expect(dialog).toHaveTextContent('Your name and email are filled in for you.');
    expect(dialog).toHaveTextContent(
      'See the sightings you have sent in one place, including earlier ones sent with the same email address.',
    );
    expect(dialog).toHaveTextContent("You don't need an account to record a sighting.");
    expect(screen.getByRole('button', { name: 'Not now' })).toHaveFocus();
  });

  it('closes with Not now', () => {
    const onClose = renderModal();

    fireEvent.click(screen.getByRole('button', { name: 'Not now' }));

    expect(onClose).toHaveBeenCalledOnce();
  });

  it('closes with Escape', () => {
    const onClose = renderModal();

    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }));

    expect(onClose).toHaveBeenCalledOnce();
  });

  it('links to the registration page and closes', () => {
    const onClose = renderModal();

    fireEvent.click(screen.getByRole('link', { name: 'Create an account' }));

    expect(screen.getByRole('heading', { name: 'Registration page' })).toBeInTheDocument();
    expect(onClose).toHaveBeenCalledOnce();
  });
});
