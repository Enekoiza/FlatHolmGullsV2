import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  deleteAdminPhoto,
  downloadBirdDocuments,
  getAdminBird,
  getAdminGalleryPhotos,
  getAdminPhotoBlobUrl,
  moderateAdminPhoto,
  reportPhoto,
  submitSighting,
  submitSightingBatch,
} from './api';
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
  // A 204 has no body, and the Response constructor rejects one.
  const payload = status === 204 ? null : JSON.stringify(body);
  return vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(payload, { status }));
}

const requestedUrl = (fetchMock: ReturnType<typeof stubFetch>) => {
  const input = fetchMock.mock.calls[0][0];
  return typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
};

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

describe('submitSightingBatch', () => {
  it('sends one batch request with each bird and its photos', async () => {
    const fetchMock = stubFetch(200, { results: [] });
    const bird = { ring: ' J64 ', colour: 'Blue', species: 'Herring Gull', status: 'Alive', notes: '' } as const;

    await submitSightingBatch({
      date: '2026-10-01',
      lat: 51.377,
      lon: -3.121,
      observer: ' Ann ',
      email: 'ann@example.com',
      notifyOnFutureSightings: true,
      birds: [
        { ...bird, submissionId: '7f0c1d8e-4a2b-4c3d-9e1f-5a6b7c8d9e0f', photos: [] },
        {
          ...bird,
          ring: 'J65',
          status: 'Dead',
          notes: ' Limping ',
          photos: [new File(['a'], 'a.jpg'), new File(['b'], 'b.jpg')],
        },
      ],
    });

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0];
    expect(url as string).toMatch(/\/sightings\/batch$/);
    expect(init?.method).toBe('POST');
    const form = init?.body as FormData;
    expect(form.get('Date')).toBe('2026-10-01');
    expect(form.get('Latitude')).toBe('51.377');
    expect(form.get('Longitude')).toBe('-3.121');
    expect(form.get('ObserverName')).toBe('Ann');
    expect(form.get('Email')).toBe('ann@example.com');
    expect(form.get('NotifyOnFutureSightings')).toBe('true');
    expect(JSON.parse(form.get('Birds') as string)).toEqual([
      {
        submissionId: '7f0c1d8e-4a2b-4c3d-9e1f-5a6b7c8d9e0f',
        colourRingCode: 'J64',
        ringColour: 'Blue',
        species: 'HerringGull',
        status: 'Alive',
        notes: '',
      },
      { colourRingCode: 'J65', ringColour: 'Blue', species: 'HerringGull', status: 'Dead', notes: 'Limping' },
    ]);
    expect(form.getAll('Photos[0]')).toHaveLength(0);
    expect((form.getAll('Photos[1]') as File[]).map((f) => f.name)).toEqual(['a.jpg', 'b.jpg']);
  });
});

describe('downloadBirdDocuments', () => {
  // jsdom implements neither URL method; the timer is the one that releases the file.
  beforeEach(() => {
    vi.useFakeTimers();
    Object.assign(URL, { createObjectURL: () => 'blob:file', revokeObjectURL: () => {} });
  });
  afterEach(() => {
    vi.runAllTimers();
    vi.useRealTimers();
    Reflect.deleteProperty(URL, 'createObjectURL');
    Reflect.deleteProperty(URL, 'revokeObjectURL');
  });

  it('downloads the documents of several birds', async () => {
    const fetchMock = stubFetch(200, 'file');
    const saved: string[] = [];
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download);
    });

    await downloadBirdDocuments(['abc', 'def'], 'pdf');

    const url = new URL(fetchMock.mock.calls[0][0] as string, 'http://test');
    expect(url.pathname).toMatch(/\/birds\/documents$/);
    expect(url.searchParams.getAll('publicId')).toEqual(['abc', 'def']);
    expect(url.searchParams.get('format')).toBe('pdf');
    expect(saved).toEqual(['Gulls-Data.pdf']);
  });

  it('asks to wait when downloads are rate limited', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 429 }));

    await expect(downloadBirdDocuments(['abc'], 'xlsx')).rejects.toMatchObject({
      status: 429,
      message: 'Too many downloads. Please wait a minute and try again.',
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

describe('photo moderation', () => {
  // jsdom implements neither URL method.
  beforeEach(() => {
    Object.assign(URL, { createObjectURL: () => 'blob:file', revokeObjectURL: () => {} });
  });
  afterEach(() => {
    Reflect.deleteProperty(URL, 'createObjectURL');
    Reflect.deleteProperty(URL, 'revokeObjectURL');
  });

  it('asks for the page with the chosen filter', async () => {
    const fetchMock = stubFetch(200, { photos: [], totalCount: 0, page: 2, pageSize: 50 });

    await getAdminGalleryPhotos(2, 50, 'hidden');

    expect(requestedUrl(fetchMock)).toContain('/admin/photos?page=2&pageSize=50&filter=hidden');
  });

  it.each(['review', 'hide', 'show'] as const)('sends PUT /admin/photos/:id/%s', async (action) => {
    const fetchMock = stubFetch(204, null);

    await moderateAdminPhoto(7, action);

    expect(requestedUrl(fetchMock)).toContain(`/admin/photos/7/${action}`);
    expect(fetchMock.mock.calls[0][1]?.method).toBe('PUT');
  });

  it('sends DELETE /admin/photos/:id and rejects on failure', async () => {
    const fetchMock = stubFetch(404, { code: 'photo_not_found', detail: 'Missing.' });

    await expect(deleteAdminPhoto(9)).rejects.toThrow();

    expect(requestedUrl(fetchMock)).toContain('/admin/photos/9');
    expect(fetchMock.mock.calls[0][1]?.method).toBe('DELETE');
  });

  it('loads an admin photo through the authenticated route and returns an object URL', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response('image', { status: 200 }));

    const url = await getAdminPhotoBlobUrl('/admin/photos/4/thumb');

    expect(requestedUrl(fetchMock)).toContain('/admin/photos/4/thumb');
    expect(url).toBe('blob:file');
  });

  it('passes the abort signal to fetch', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response('image', { status: 200 }));
    const controller = new AbortController();

    await getAdminPhotoBlobUrl('/admin/photos/4/thumb', controller.signal);

    expect(fetchMock.mock.calls[0][1]?.signal).toBe(controller.signal);
  });

  it('rejects with the status when an admin photo cannot be loaded', async () => {
    stubFetch(404, null);

    await expect(getAdminPhotoBlobUrl('/admin/photos/4/file')).rejects.toMatchObject({ status: 404 });
  });

  it('reports a photo with an anonymous POST', async () => {
    const fetchMock = stubFetch(204, null);

    await reportPhoto(3);

    expect(requestedUrl(fetchMock)).toContain('/photos/3/report');
    expect(fetchMock.mock.calls[0][1]?.method).toBe('POST');
    expect(sentHeaders(fetchMock).has('Authorization')).toBe(false);
  });
});

describe('session role', () => {
  afterEach(() => localStorage.clear());

  it('treats a token stored without a role as signed out', async () => {
    localStorage.setItem('fhg_token', 'legacy');
    vi.resetModules();
    const fresh = await import('./api');

    expect(fresh.getSessionRole()).toBeNull();
    expect(fresh.isAuthenticated()).toBe(false);
  });

  it('keeps the role of the account that signed in', async () => {
    stubFetch(200, {
      accessToken: 't',
      expiresAtUtc: '2099-01-01T00:00:00Z',
      tokenType: 'Bearer',
      role: 'user',
      firstName: 'Ana',
      surname: 'Bee',
      email: 'ana@example.org',
    });
    vi.resetModules();
    const fresh = await import('./api');

    await fresh.login('ana@example.org', 'a long password', true);

    expect(fresh.getSessionRole()).toBe('user');
    expect(fresh.getSession()?.email).toBe('ana@example.org');
  });
});

describe('submitting while signed in', () => {
  afterEach(() => localStorage.clear());

  const signedIn = async () => {
    localStorage.setItem('fhg_token', 'the-token');
    localStorage.setItem('fhg_token_expiry', '2099-01-01T00:00:00Z');
    localStorage.setItem('fhg_session', JSON.stringify({ role: 'user' }));
    vi.resetModules();
    return await import('./api');
  };

  const batch = { date: '2026-10-01', lat: 51, lon: -3, observer: '', email: '', notifyOnFutureSightings: false, birds: [] };

  it('sends the token with one gull and with several', async () => {
    const fresh = await signedIn();
    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockImplementation(() => Promise.resolve(new Response('{"results":[]}', { status: 201 })));

    await fresh.submitSighting(input);
    await fresh.submitSightingBatch(batch);

    for (const [, init] of fetchMock.mock.calls) {
      expect(new Headers(init?.headers).get('Authorization')).toBe('Bearer the-token');
    }
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });

  it('ends the session without leaving the page when the API rejects the token', async () => {
    const fresh = await signedIn();
    const changed = vi.fn();
    const unauthorized = vi.fn();
    fresh.setSessionChangeHandler(changed);
    fresh.setUnauthorizedHandler(unauthorized);
    stubFetch(401, { code: 'session_expired' });

    await expect(fresh.submitSighting(input)).rejects.toMatchObject({ code: 'session_expired' });

    expect(fresh.getSessionRole()).toBeNull();
    expect(changed).toHaveBeenCalled();
    expect(unauthorized).not.toHaveBeenCalled();
  });

  it('does not send anonymously once the session has expired on this device', async () => {
    const fresh = await signedIn();
    const fetchMock = stubFetch(201, {});
    vi.spyOn(Date, 'now').mockReturnValue(Date.parse('2100-01-01T00:00:00Z'));

    await expect(fresh.submitSighting(input)).rejects.toMatchObject({ code: 'session_expired' });

    expect(fetchMock).not.toHaveBeenCalled();
  });
});

describe('an expired stored session', () => {
  afterEach(() => localStorage.clear());

  const stored = async (expiresAtUtc: string) => {
    localStorage.setItem('fhg_token', 'the-token');
    localStorage.setItem('fhg_token_expiry', expiresAtUtc);
    localStorage.setItem('fhg_session', JSON.stringify({ role: 'user' }));
    vi.resetModules();
    const fresh = await import('./api');
    const unauthorized = vi.fn();
    fresh.setUnauthorizedHandler(unauthorized);
    return { fresh, unauthorized };
  };

  const expired = async () => {
    const result = await stored('2099-01-01T00:00:00Z');
    vi.spyOn(Date, 'now').mockReturnValue(Date.parse('2100-01-01T00:00:00Z'));
    return result;
  };

  it('reads as signed out without changing anything', async () => {
    const { fresh, unauthorized } = await expired();

    expect(fresh.getSession()).toBeNull();
    expect(localStorage.getItem('fhg_token')).toBe('the-token');
    expect(unauthorized).not.toHaveBeenCalled();
  });

  it('is ended once, with notice', async () => {
    const { fresh, unauthorized } = await expired();

    fresh.endExpiredSession();
    fresh.endExpiredSession();

    expect(localStorage.getItem('fhg_token')).toBeNull();
    expect(unauthorized).toHaveBeenCalledTimes(1);
  });

  it('leaves a valid session alone', async () => {
    const { fresh, unauthorized } = await stored('2099-01-01T00:00:00Z');

    fresh.endExpiredSession();

    expect(localStorage.getItem('fhg_token')).toBe('the-token');
    expect(unauthorized).not.toHaveBeenCalled();
  });

  it('still stops a submission after the expiry has been noticed', async () => {
    const { fresh } = await expired();
    const fetchMock = stubFetch(201, {});

    fresh.getSession();

    await expect(fresh.submitSighting(input)).rejects.toMatchObject({ code: 'session_expired' });
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
