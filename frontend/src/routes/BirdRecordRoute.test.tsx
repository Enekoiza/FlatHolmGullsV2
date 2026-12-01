import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { Link, MemoryRouter, Route, Routes } from 'react-router-dom';
import { BirdRecordRoute } from './BirdRecordRoute';
import * as api from '../services/api';
import type { BirdRecordDto } from '../services/api';

vi.mock('../services/api');
vi.mock('../components/PageMeta', () => ({ PageMeta: () => null }));
vi.mock('../pages/BirdRecordPage', () => ({
  BirdRecordPage: ({ record }: { record: BirdRecordDto }) => <div>Record of {record.bird.colourRingCode}</div>,
}));

beforeEach(() => {
  vi.resetAllMocks();
});

function response(colourRingCode: string) {
  return {
    birds: [
      {
        bird: { publicId: '0123456789abcdef', colourRingCode, species: null } as BirdRecordDto['bird'],
        sightings: [],
        photos: [],
      },
    ],
  };
}

describe('BirdRecordRoute', () => {
  it('shows the skeleton again while another bird is looked up', async () => {
    const user = userEvent.setup();
    vi.mocked(api.lookupBird)
      .mockResolvedValueOnce(response('J64'))
      .mockReturnValueOnce(new Promise(() => {}));

    render(
      <MemoryRouter initialEntries={['/bird/J64']}>
        <Link to="/bird/K10">Next bird</Link>
        <Routes>
          <Route path="/bird/:ring" element={<BirdRecordRoute />} />
        </Routes>
      </MemoryRouter>,
    );
    expect(screen.getByRole('status')).toHaveTextContent('Loading bird record…');
    await screen.findByText('Record of J64');
    expect(screen.queryByRole('status')).not.toBeInTheDocument();

    await user.click(screen.getByRole('link', { name: 'Next bird' }));

    expect(screen.getByRole('status')).toHaveTextContent('Loading bird record…');
    expect(screen.queryByText('Record of J64')).not.toBeInTheDocument();
    expect(api.lookupBird).toHaveBeenLastCalledWith({ metalRing: 'K10', colourRingColour: undefined });
  });
});
