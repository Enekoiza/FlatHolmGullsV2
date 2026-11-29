import { afterEach, describe, expect, it, vi } from 'vitest';
import { getAdminBird, submitSighting } from './api';
import type { SubmitSightingInput } from './api';

const input: SubmitSightingInput = {
  ring: 'J64',
  colour: 'Blue',
  species: 'Herring Gull',
  date: '2026-10-01',
  status: 'Alive',
  lat: 51.377,
  lon: -3.121,
  observer: '',
  email: '',
  notes: '',
  notifyOnFutureSightings: false,
  photos: [],
};

function stubFetch(status: number, body: unknown) {
  return vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify(body), { status }));
}

const sentHeaders = (fetchMock: ReturnType<typeof stubFetch>) => new Headers(fetchMock.mock.calls[0][1]?.headers);

afterEach(() => vi.restoreAllMocks());

describe('submitSighting', () => {
  it('sends the Idempotency-Key header when a submission id is given', async () => {
    const fetchMock = stubFetch(201, { spotId: 1, publicId: 'abc', photoNames: [] });

    await submitSighting({ ...input, submissionId: '7f0c1d8e-4a2b-4c3d-9e1f-5a6b7c8d9e0f' });

    expect(sentHeaders(fetchMock).get('Idempotency-Key')).toBe('7f0c1d8e-4a2b-4c3d-9e1f-5a6b7c8d9e0f');
  });

  it('omits the header without a submission id', async () => {
    const fetchMock = stubFetch(201, { spotId: 1, publicId: 'abc', photoNames: [] });

    await submitSighting(input);

    expect(sentHeaders(fetchMock).has('Idempotency-Key')).toBe(false);
  });

  it('exposes the problem code on ApiError', async () => {
    stubFetch(422, { code: 'idempotency_key_reused', detail: 'Already recorded.' });

    await expect(submitSighting(input)).rejects.toMatchObject({
      status: 422,
      code: 'idempotency_key_reused',
      message: 'Already recorded.',
    });
  });
});

describe('getAdminBird', () => {
  it('requests the bird by its encoded metal ring', async () => {
    const fetchMock = stubFetch(200, { metalRing: 'GB/1 2' });

    await getAdminBird('GB/1 2');

    expect(fetchMock.mock.calls[0][0] as string).toMatch(/\/admin\/birds\/GB%2F1%202$/);
  });

  it('rejects when the bird is not found', async () => {
    stubFetch(404, { code: 'bird_not_found' });

    await expect(getAdminBird('GBT00001')).rejects.toMatchObject({ status: 404 });
  });
});
