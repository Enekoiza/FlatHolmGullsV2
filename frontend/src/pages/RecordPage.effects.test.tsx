import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { RecordPage } from './RecordPage';

vi.mock('../maps', () => ({ RecordMap: () => null }));

const page = (colours: string[]) => (
  <MemoryRouter>
    <RecordPage onSubmit={vi.fn()} onSubmitBatch={vi.fn()} onBatchSaved={vi.fn()} colours={colours} />
  </MemoryRouter>
);

describe('RecordPage ring colour', () => {
  it('moves to an available colour when the selected one is withdrawn', () => {
    const { rerender } = render(page(['Blue', 'Orange']));

    rerender(page(['Orange', 'Green']));

    expect(screen.getByDisplayValue<HTMLSelectElement>('Orange').value).toBe('Orange');
  });

  it('keeps the selected colour while it is still available', () => {
    const { rerender } = render(page(['Blue', 'Orange']));

    rerender(page(['Orange', 'Blue']));

    expect(screen.getByDisplayValue<HTMLSelectElement>('Blue').value).toBe('Blue');
  });
});

describe('RecordPage photo previews', () => {
  const createObjectURL = vi.fn((file: Blob) => `blob:${(file as File).name}`);
  const revokeObjectURL = vi.fn();

  // jsdom implements neither method, so they are added for these tests and removed afterwards.
  beforeEach(() => {
    vi.clearAllMocks();
    Object.assign(URL, { createObjectURL, revokeObjectURL });
  });

  afterEach(() => {
    // Unmount while the stubs are still in place: the page releases its previews on the way out.
    cleanup();
    Reflect.deleteProperty(URL, 'createObjectURL');
    Reflect.deleteProperty(URL, 'revokeObjectURL');
  });

  async function attach(...names: string[]) {
    const user = userEvent.setup();
    const view = render(page(['Blue']));
    const input = document.querySelector<HTMLInputElement>('input[type="file"]')!;
    await user.upload(
      input,
      names.map((name) => new File(['x'], name, { type: 'image/png' })),
    );
    await screen.findAllByRole('button', { name: 'Remove photo' });
    return { user, ...view };
  }

  const previews = () => [...document.querySelectorAll('img')].map((img) => img.getAttribute('src'));

  it('shows a preview for each attached photo', async () => {
    await attach('a.png', 'b.png');

    expect(previews()).toEqual(['blob:a.png', 'blob:b.png']);
  });

  it('releases the preview of a removed photo and keeps the others', async () => {
    const { user } = await attach('a.png', 'b.png');

    await user.click(screen.getAllByRole('button', { name: 'Remove photo' })[0]);

    expect(revokeObjectURL).toHaveBeenCalledWith('blob:a.png');
    expect(previews()).toEqual(['blob:b.png']);
  });

  it('releases every preview when the page is left', async () => {
    const { unmount } = await attach('a.png', 'b.png');

    unmount();

    expect(revokeObjectURL).toHaveBeenCalledWith('blob:a.png');
    expect(revokeObjectURL).toHaveBeenCalledWith('blob:b.png');
  });
});
