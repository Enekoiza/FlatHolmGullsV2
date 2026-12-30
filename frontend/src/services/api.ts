import type { LifeStatus, Species } from '../types';
import { safeGet, safeRemove, safeSet } from './storage';

const API_BASE = import.meta.env.VITE_API_URL ?? 'http://localhost:5297';
const TOKEN_KEY = 'fhg_token';
const EXPIRY_KEY = 'fhg_token_expiry';
const SESSION_KEY = 'fhg_session';

const SPECIES_ENUM: Record<Species, string> = {
  'Lesser Black-backed Gull': 'LesserBlackBackedGull',
  'Herring Gull': 'HerringGull',
  'Great Black-backed Gull': 'GreatBlackBackedGull',
};

export class ApiError extends Error {
  status: number;
  fieldErrors: Record<string, string[]>;
  // The problem-details `code` the API sends, for callers that react to a specific failure.
  code: string | undefined;

  constructor(message: string, status: number, fieldErrors: Record<string, string[]> = {}, code?: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.fieldErrors = fieldErrors;
    this.code = code;
  }
}

// Auth falls back to session-only (in-memory) when storage is unavailable — see storage.ts.
let token: string | null = safeGet(TOKEN_KEY);
let expiryUtc: string | null = safeGet(EXPIRY_KEY);

export type Role = 'admin' | 'user';

export interface SessionUser {
  role: Role;
  firstName: string | null;
  surname: string | null;
  email: string | null;
}

function readStoredSession(): SessionUser | null {
  try {
    const stored = JSON.parse(safeGet(SESSION_KEY) ?? 'null') as SessionUser | null;
    return stored?.role === 'admin' || stored?.role === 'user' ? stored : null;
  } catch {
    return null;
  }
}

let session: SessionUser | null = readStoredSession();

// A token stored before roles existed says nothing about who it belongs to, and the API no
// longer accepts it either.
if (token && !session) setToken(null);

export function getToken(): string | null {
  return token;
}

function setToken(value: string | null, expiresAtUtc: string | null = null, user: SessionUser | null = null): void {
  token = value;
  expiryUtc = expiresAtUtc;
  session = user;
  if (value) {
    safeSet(TOKEN_KEY, value);
  } else {
    safeRemove(TOKEN_KEY);
  }
  if (expiresAtUtc) {
    safeSet(EXPIRY_KEY, expiresAtUtc);
  } else {
    safeRemove(EXPIRY_KEY);
  }
  if (user) {
    safeSet(SESSION_KEY, JSON.stringify(user));
  } else {
    safeRemove(SESSION_KEY);
  }
}

export function getSession(): SessionUser | null {
  return isAuthenticated() ? session : null;
}

export function getSessionRole(): Role | null {
  return getSession()?.role ?? null;
}

export function clearToken(): void {
  setToken(null);
}

// A visitor's clock can run ahead of the server's — comparing a server-issued expiry against
// Date.now() with zero tolerance would then treat a token the server still considers valid as
// already expired, purely because of local clock drift. This never makes an actually-expired
// token look valid for longer (the server rejects it with its own 401 regardless of what the
// client believes) — it only avoids a premature client-side logout that the server disagrees with.
const CLOCK_SKEW_TOLERANCE_MS = 60_000;

function isExpired(): boolean {
  if (!expiryUtc) return false;
  const expiresAt = Date.parse(expiryUtc);
  return !Number.isNaN(expiresAt) && expiresAt <= Date.now() - CLOCK_SKEW_TOLERANCE_MS;
}

export function isAuthenticated(): boolean {
  return Boolean(token) && !isExpired();
}

let onUnauthorized: (() => void) | null = null;

export function setUnauthorizedHandler(handler: (() => void) | null): void {
  onUnauthorized = handler;
}

// Kept apart from isAuthenticated(), which runs during render and so must not change anything.
export function endExpiredSession(): void {
  if (!token || !isExpired()) return;
  clearToken();
  onUnauthorized?.();
}

// Fires when another tab signs in or out, so this one shows the same state.
let onSessionChange: (() => void) | null = null;

export function setSessionChangeHandler(handler: (() => void) | null): void {
  onSessionChange = handler;
}

// The token/expiry are cached in module variables read once at load, so logging in or out in
// one tab otherwise leaves every other open tab silently using its stale in-memory copy until a
// reload or a 401. Reacting to the storage event (which only fires in OTHER tabs, never the one
// that made the change) keeps them in sync, and treats another tab's logout the same way an
// expired/401 token is already handled here.
if (typeof window !== 'undefined') {
  window.addEventListener('storage', (event) => {
    if (event.key !== TOKEN_KEY && event.key !== EXPIRY_KEY && event.key !== SESSION_KEY) return;
    const hadToken = token !== null;
    token = safeGet(TOKEN_KEY);
    expiryUtc = safeGet(EXPIRY_KEY);
    session = readStoredSession();
    onSessionChange?.();
    if (hadToken && !token) {
      onUnauthorized?.();
    }
  });
}

// `silent` skips clearToken() entirely (not just the onUnauthorized redirect) — for background
// calls like NotificationBell's poll, where forcing a full-page navigation to /login could
// unmount an admin's in-progress, unsaved edit in AdminPage with no warning. clearToken() writes
// to localStorage, which fires the 'storage' listener below in every OTHER open tab — so even a
// "skip onUnauthorized here" version of this would still force-navigate any other tab the admin
// has open, which is exactly the surprise this exists to prevent. Leaving the token in place
// means it's still attached to the next request; that request either succeeds (the 401 was
// transient — a deploy, a load balancer hiccup) or genuinely 401s again, and THAT one, not being
// silent, correctly clears the token and redirects everywhere.
async function authedError(res: Response, options: { silent?: boolean } = {}): Promise<ApiError> {
  if (res.status === 401 && !options.silent) {
    clearToken();
    onUnauthorized?.();
  }
  return await toApiError(res);
}

// `Response.json()` is typed as `any`; this is the one place that trusts the API's response shape.
async function readJson<T>(res: Response): Promise<T> {
  return (await res.json()) as T;
}

interface ProblemBody {
  detail?: string;
  title?: string;
  errors?: Record<string, string[]>;
  code?: string;
}

async function toApiError(res: Response): Promise<ApiError> {
  const body = await readJson<ProblemBody | null>(res).catch(() => null);
  const fieldErrors = body?.errors ?? {};
  const firstFieldError = Object.values(fieldErrors).flat()[0];
  const message =
    firstFieldError ?? body?.detail ?? body?.title ?? `Request failed (${res.status}).`;
  return new ApiError(message, res.status, fieldErrors, body?.code);
}

export interface LoginResult extends SessionUser {
  accessToken: string;
  expiresAtUtc: string;
  tokenType: string;
}

function startSession(data: LoginResult): void {
  const { role, firstName, surname, email } = data;
  setToken(data.accessToken, data.expiresAtUtc, { role, firstName, surname, email });
}

export async function login(username: string, password: string, keepSignedIn = false): Promise<LoginResult> {
  const res = await fetch(`${API_BASE}/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ emailOrUsername: username, password, keepSignedIn }),
  });
  if (!res.ok) throw await toApiError(res);
  const data = await readJson<LoginResult>(res);
  startSession(data);
  return data;
}

export interface SubmitSightingInput {
  ring: string;
  colour: string;
  species: Species;
  date: string;
  status: LifeStatus;
  lat: number;
  lon: number;
  observer: string;
  email: string;
  notes: string;
  notifyOnFutureSightings: boolean;
  photos: File[];
  // Sent as Idempotency-Key, so retrying the same submission cannot record it twice.
  submissionId?: string;
}

export interface SubmitSightingResult {
  spotId: number;
  // Never the metal ring — used to build the bird's public record page URL.
  publicId: string;
  photoNames: string[];
}

export interface BirdDetailsDto {
  // Never the metal ring — the backend deliberately never returns it here. Used for the record
  // page URL (when the bird has no colour ring) and the document-download link.
  publicId: string;
  species: string | null;
  sex: string | null;
  alive: boolean;
  age: string | null;
  colourRingCode: string | null;
  colourRingColour: string | null;
  colourRingPosition: string | null;
  latitude: number | null;
  longitude: number | null;
  gridRef: string | null;
  placeName: string | null;
  ringedDateUtc: string | null;
  ringedDateDisplay: string | null;
}

export interface SightingDto {
  spotId: number;
  sightedDateUtc: string;
  sightedDateDisplay: string;
  // Nullable in the backend (Spotlog.SubmissionTs) — legacy rows predate this column.
  submissionDateUtc: string | null;
  latitude: number;
  longitude: number;
  status: string;
  placeName: string | null;
  gridRef: string | null;
  age: string | null;
}

export interface PhotoDto {
  id: number;
  photoName: string;
  url: string;
  spotId: number | null;
}

/** Prefixes a photo's relative /photos/... URL with the API origin. */
export function photoUrl(photo: PhotoDto): string {
  return `${API_BASE}${photo.url}`;
}

/** Prefixes a gallery photo's relative /photos/thumb/... URL with the API origin. */
export function photoThumbnailUrl(photo: { thumbnailUrl: string }): string {
  return `${API_BASE}${photo.thumbnailUrl}`;
}

/**
 * Loads an admin-only photo route (hidden photos included) with the bearer token and returns an
 * object URL for it. Silent on 401 so a page of failing thumbnails doesn't clear the token 100 times.
 * Pass a signal so a thumbnail that leaves the page stops counting against the server.
 */
export async function getAdminPhotoBlobUrl(path: string, signal?: AbortSignal): Promise<string> {
  const res = await fetch(`${API_BASE}${path}`, { headers: authHeaders(), signal });
  if (!res.ok) throw await authedError(res, { silent: true });
  return URL.createObjectURL(await res.blob());
}

/** Releases an object URL returned by getAdminPhotoBlobUrl. */
export function releasePhotoBlobUrl(url: string): void {
  URL.revokeObjectURL(url);
}

/** Rewrites a news body's embedded img/iframe src="/photos/..." or "/embeds/..." to the API origin. */
export function resolveNewsBodyAssets(body: string): string {
  return body
    .replaceAll('src="/photos/', `src="${API_BASE}/photos/`)
    .replaceAll('src="/embeds/', `src="${API_BASE}/embeds/`);
}

export interface BirdRecordDto {
  bird: BirdDetailsDto;
  sightings: SightingDto[];
  photos: PhotoDto[];
}

export interface BirdLookupResponse {
  birds: BirdRecordDto[];
}

function authHeaders(): Record<string, string> {
  return token ? { Authorization: `Bearer ${token}` } : {};
}

/** Enough to resolve which bird a sighting belongs to and jump to its record page. */
export interface SightingRef {
  spotId: number;
  ring: string | null;
  metalRing: string | null;
  colourRingCode: string | null;
}

export interface RecentSighting extends SightingRef {
  dateDisplay: string;
  latitude: number;
  longitude: number;
  placeName: string | null;
  observer: string | null;
}

export interface AdminOverview {
  ringedGulls: number;
  totalSightings: number;
  observers: number;
  distinctVisitorsLastWeek: number;
  sightingsLast30Days: number;
  recent: RecentSighting[];
}

export interface Observer {
  name: string | null;
  email: string | null;
  sightings: number;
  lastSubmittedDisplay: string | null;
}

export interface Subscriber {
  id: number;
  ring: string;
  metalRing: string;
  name: string | null;
  email: string;
  createdDisplay: string;
  isActive: boolean;
}

export async function getAdminSubscribers(): Promise<Subscriber[]> {
  const res = await fetch(`${API_BASE}/admin/subscribers`, { headers: authHeaders() });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function setSubscriberActive(id: number, isActive: boolean): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/subscribers/${id}/active`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ isActive }),
  });
  if (!res.ok) throw await authedError(res);
}

export async function getAdminOverview(): Promise<AdminOverview> {
  const res = await fetch(`${API_BASE}/admin/overview`, { headers: authHeaders() });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export interface Notification {
  id: number;
  type: 'BirdReportedDead' | 'DeadBirdReportedAlive';
  message: string;
  ring: string | null;
  metalRing: string | null;
  spotId: number | null;
  createdDisplay: string;
}

export interface NotificationsResponse {
  notifications: Notification[];
  total: number;
}

export async function getNotifications(options: { silent?: boolean } = {}): Promise<NotificationsResponse> {
  const res = await fetch(`${API_BASE}/admin/notifications`, { headers: authHeaders() });
  if (!res.ok) throw await authedError(res, options);
  return await readJson(res);
}

/** Marks the given notifications as read. An empty list marks every pending one. */
export async function markNotificationsRead(ids: number[] = []): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/notifications/read`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ ids }),
  });
  if (!res.ok) throw await authedError(res);
}

export interface SightingRow extends SightingRef {
  species: string | null;
  dateDisplay: string;
  sortKey: string;
  latitude: number;
  longitude: number;
  placeName: string | null;
  observer: string | null;
  observerEmail: string | null;
  notes: string | null;
}

export interface SightingsPage {
  items: SightingRow[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export async function getAdminSightings(page = 1, pageSize = 200, userId?: string): Promise<SightingsPage> {
  const filter = userId ? `&userId=${encodeURIComponent(userId)}` : '';
  const res = await fetch(`${API_BASE}/admin/sightings?page=${page}&pageSize=${pageSize}${filter}`, {
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export interface GalleryPhoto {
  id: number;
  photoName: string;
  url: string;
  thumbnailUrl: string;
  metalRing: string | null;
  displayRing: string | null;
  spotId: number | null;
  sightedDate: string | null;
  sightedDateDisplay: string | null;
  submissionDate: string | null;
  submissionDateDisplay: string | null;
  isHidden: boolean;
  reviewedAt: string | null;
  reportCount: number;
  lastReportedAt: string | null;
}

export type GalleryFilter = 'all' | 'pending' | 'hidden' | 'reported';

export type PhotoModerationAction = 'review' | 'hide' | 'show';

export interface GalleryPhotosResponse {
  photos: GalleryPhoto[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export async function getAdminGalleryPhotos(
  page = 1,
  pageSize = 100,
  filter: GalleryFilter = 'all',
): Promise<GalleryPhotosResponse> {
  const res = await fetch(`${API_BASE}/admin/photos?page=${page}&pageSize=${pageSize}&filter=${filter}`, {
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function moderateAdminPhoto(id: number, action: PhotoModerationAction): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/photos/${id}/${action}`, {
    method: 'PUT',
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
}

export async function deleteAdminPhoto(id: number): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/photos/${id}`, {
    method: 'DELETE',
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
}

/** Anonymous: flags a photo as inappropriate for an administrator to review. No page calls it yet; the endpoint exists for a future report button. */
export async function reportPhoto(id: number): Promise<void> {
  const res = await fetch(`${API_BASE}/photos/${id}/report`, { method: 'POST' });
  if (!res.ok) throw new Error('We could not send your report. Please try again later.');
}

export interface ImportFieldMapping {
  key: string;
  label: string;
  required: boolean;
  detectedColumn: string | null;
  expectedColumns: string[];
}

export interface ImportPreview {
  columns: string[];
  rowCount: number;
  sampleRows: string[][];
  fields: ImportFieldMapping[];
}

export interface ImportResult {
  inserted: number;
  skipped: number;
  errors: { row: number; message: string }[];
}

export async function importPreview(file: File): Promise<ImportPreview> {
  const form = new FormData();
  form.append('file', file, file.name);
  const res = await fetch(`${API_BASE}/admin/import/preview`, {
    method: 'POST',
    headers: authHeaders(),
    body: form,
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function importCommit(
  file: File,
  mapping: Record<string, string>,
): Promise<ImportResult> {
  const form = new FormData();
  form.append('file', file, file.name);
  form.append('mapping', JSON.stringify(mapping));
  const res = await fetch(`${API_BASE}/admin/import/commit`, {
    method: 'POST',
    headers: authHeaders(),
    body: form,
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function importSpotlogsPreview(file: File): Promise<ImportPreview> {
  const form = new FormData();
  form.append('file', file, file.name);
  const res = await fetch(`${API_BASE}/admin/import/spotlogs/preview`, {
    method: 'POST',
    headers: authHeaders(),
    body: form,
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function importSpotlogsCommit(
  file: File,
  mapping: Record<string, string>,
): Promise<ImportResult> {
  const form = new FormData();
  form.append('file', file, file.name);
  form.append('mapping', JSON.stringify(mapping));
  const res = await fetch(`${API_BASE}/admin/import/spotlogs/commit`, {
    method: 'POST',
    headers: authHeaders(),
    body: form,
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export type ImportKind = 'gulls' | 'spotlogs';

export async function downloadImportTemplate(kind: ImportKind, format: 'csv' | 'xlsx'): Promise<void> {
  const path = kind === 'gulls' ? '/admin/import/template' : '/admin/import/spotlogs/template';
  const query = new URLSearchParams({ format });
  const res = await fetch(`${API_BASE}${path}?${query.toString()}`, { headers: authHeaders() });
  if (!res.ok) throw await authedError(res);
  await saveResponseAsFile(res, `${kind}-import-template.${format}`);
}

export async function recordVisit(): Promise<void> {
  try {
    await fetch(`${API_BASE}/visits`, { method: 'POST' });
  } catch {
    // Visit tracking is best-effort; never surface errors to the user.
  }
}

async function saveResponseAsFile(res: Response, fallbackName: string): Promise<void> {
  const blob = await res.blob();
  const disposition = res.headers.get('Content-Disposition') ?? '';
  const star = disposition.match(/filename\*=(?:UTF-8'')?([^;]+)/i);
  const plain = disposition.match(/filename="?([^";]+)"?/i);
  const filename = star
    ? decodeURIComponent(star[1].trim())
    : (plain?.[1].trim() ?? fallbackName);

  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  link.remove();
  // Revoking in the same tick as the synthetic click is a known cause of silently-failed
  // downloads in some browsers — give the download a moment to actually start first.
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export async function exportBirds(since: string, format: 'csv' | 'xlsx'): Promise<void> {
  const query = new URLSearchParams({ since, format });
  const res = await fetch(`${API_BASE}/admin/export?${query.toString()}`, { headers: authHeaders() });
  if (!res.ok) throw await authedError(res);
  await saveResponseAsFile(res, `gulls-export.${format}`);
}

export async function exportVisitors(format: 'csv' | 'xlsx', since?: string): Promise<void> {
  const query = new URLSearchParams({ format });
  if (since) query.set('since', since);
  const res = await fetch(`${API_BASE}/admin/export/visitors?${query.toString()}`, {
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
  await saveResponseAsFile(res, `visitors-export.${format}`);
}

export async function downloadBirdDocument(
  publicId: string,
  colourRingCode: string | null,
  format: 'pdf' | 'xlsx',
): Promise<void> {
  const query = new URLSearchParams({ format });
  const res = await fetch(
    `${API_BASE}/birds/${encodeURIComponent(publicId)}/document?${query.toString()}`,
  );
  if (!res.ok) throw await toApiError(res);
  const code = (colourRingCode ?? publicId).replace(/:/g, '');
  await saveResponseAsFile(res, `${code}-Data.${format}`);
}

/** One file with the data of several birds, in the order given. */
export async function downloadBirdDocuments(publicIds: string[], format: 'pdf' | 'xlsx'): Promise<void> {
  const query = new URLSearchParams({ format });
  publicIds.forEach((id) => query.append('publicId', id));
  const res = await fetch(`${API_BASE}/birds/documents?${query.toString()}`);
  // The request limit answers with an empty 429, which would otherwise explain nothing.
  if (res.status === 429) throw new ApiError('Too many downloads. Please wait a minute and try again.', 429);
  if (!res.ok) throw await toApiError(res);
  await saveResponseAsFile(res, `Gulls-Data.${format}`);
}

export interface VisitorRow {
  id: number;
  ip: string | null;
  country: string | null;
  city: string | null;
  dateDisplay: string;
  sortKey: string;
  isMobile: boolean;
  isDataSubmitted: boolean;
  isPhotoSubmitted: boolean;
  isEmailSubmitted: boolean;
}

export interface VisitorsResponse {
  total: number;
  visitors: VisitorRow[];
}

export async function getAdminVisitors(): Promise<VisitorsResponse> {
  const res = await fetch(`${API_BASE}/admin/visitors`, { headers: authHeaders() });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function getAdminObservers(): Promise<Observer[]> {
  const res = await fetch(`${API_BASE}/admin/observers`, { headers: authHeaders() });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function deleteObserver(email: string): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/observers/${encodeURIComponent(email)}`, {
    method: 'DELETE',
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
}

export interface AdminBird {
  metalRing: string;
  colourRingCode: string | null;
  colourRingColour: string | null;
  sex: string | null;
  specie: string | null;
  alive: boolean;
  age: string | null;
  colourRingPosition: string | null;
  latitude: number | null;
  longitude: number | null;
  gridRef: string | null;
  placeName: string | null;
  ringedDateUtc: string | null;
  ringedDateDisplay: string | null;
  aliveManualOverride: boolean;
  aliveOverrideSetUtc: string | null;
}

export interface UpdateAdminBirdPayload {
  sex: string | null;
  specie: string | null;
  alive: boolean;
  age: string | null;
  colourRingPosition: string | null;
  colourRingCode: string | null;
  colourRingColour: string | null;
  latitude: number | null;
  longitude: number | null;
  gridRef: string | null;
  placeName: string | null;
  ringedDateUtc: string | null;
}

export async function searchAdminBirds(search: string): Promise<AdminBird[]> {
  const res = await fetch(`${API_BASE}/admin/birds?search=${encodeURIComponent(search)}`, {
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function getAdminBird(metalRing: string): Promise<AdminBird> {
  const res = await fetch(`${API_BASE}/admin/birds/${encodeURIComponent(metalRing)}`, { headers: authHeaders() });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function updateAdminBird(metalRing: string, payload: UpdateAdminBirdPayload): Promise<AdminBird> {
  const res = await fetch(`${API_BASE}/admin/birds/${encodeURIComponent(metalRing)}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify(payload),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function clearBirdAliveOverride(metalRing: string): Promise<AdminBird> {
  const res = await fetch(`${API_BASE}/admin/birds/${encodeURIComponent(metalRing)}/alive-override/clear`, {
    method: 'POST',
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export interface AdminSpotlog {
  spotId: number;
  ts: string;
  sightedDateDisplay: string;
  submissionTs: string | null;
  latitude: number;
  longitude: number;
  email: string | null;
  gridRef: string | null;
  placeName: string | null;
  age: string | null;
  notes: string | null;
  isAlive: boolean;
  photoCount: number;
  photos?: PhotoDto[];
}

export interface UpdateAdminSpotlogPayload {
  ts: string;
  submissionTs: string | null;
  latitude: number;
  longitude: number;
  email: string | null;
  gridRef: string | null;
  placeName: string | null;
  age: string | null;
  notes: string | null;
  isAlive: boolean;
}

export async function listAdminSpotlogs(metalRing: string): Promise<AdminSpotlog[]> {
  const res = await fetch(`${API_BASE}/admin/birds/${encodeURIComponent(metalRing)}/spotlogs`, {
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function updateAdminSpotlog(spotId: number, payload: UpdateAdminSpotlogPayload): Promise<AdminSpotlog> {
  const res = await fetch(`${API_BASE}/admin/spotlogs/${spotId}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify(payload),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function deleteAdminSpotlog(spotId: number): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/spotlogs/${spotId}`, {
    method: 'DELETE',
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
}

export interface RingColourDto {
  name: string;
  enabled: boolean;
  sortOrder: number;
}

export async function getRingColours(): Promise<RingColourDto[]> {
  const res = await fetch(`${API_BASE}/ring-colours`);
  if (!res.ok) throw await toApiError(res);
  return await readJson(res);
}

export async function updateRingColour(name: string, enabled: boolean): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/ring-colours/${encodeURIComponent(name)}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ enabled }),
  });
  if (!res.ok) throw await authedError(res);
}

export interface NotificationRecipient {
  id: number;
  email: string;
  isActive: boolean;
  createdDisplay: string;
}

export async function getAdminNotificationRecipients(): Promise<NotificationRecipient[]> {
  const res = await fetch(`${API_BASE}/admin/notification-recipients`, { headers: authHeaders() });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function addAdminNotificationRecipient(email: string): Promise<NotificationRecipient> {
  const res = await fetch(`${API_BASE}/admin/notification-recipients`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ email }),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function setAdminNotificationRecipientActive(id: number, isActive: boolean): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/notification-recipients/${id}/active`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ isActive }),
  });
  if (!res.ok) throw await authedError(res);
}

export async function deleteAdminNotificationRecipient(id: number): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/notification-recipients/${id}`, {
    method: 'DELETE',
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
}

export interface MySubscription {
  id: number;
  ring: string;
  isActive: boolean;
}

export interface MySubscriptionsResult {
  email: string;
  subscriptions: MySubscription[];
}

export async function getMySubscriptions(token: string): Promise<MySubscriptionsResult> {
  const res = await fetch(`${API_BASE}/subscriptions/${encodeURIComponent(token)}`);
  if (!res.ok) throw await toApiError(res);
  return await readJson(res);
}

export async function updateMySubscriptions(
  token: string,
  subscriptions: { id: number; isActive: boolean }[],
): Promise<void> {
  const res = await fetch(`${API_BASE}/subscriptions/${encodeURIComponent(token)}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ subscriptions }),
  });
  if (!res.ok) throw await toApiError(res);
}

export interface YearCount {
  year: number;
  sightings: number;
}

export interface CountryCount {
  country: string;
  visitors: number;
}

export interface OldestBird {
  ring: string;
  colourRingCode: string;
  colourRingColour: string;
  ringedYear: number;
  yearsSinceRinging: number;
}

export interface StatisticsResult {
  sightingsByYear: YearCount[];
  visitorCountries: CountryCount[];
  oldestLivingBirds: OldestBird[];
}

export async function getStatistics(): Promise<StatisticsResult> {
  const res = await fetch(`${API_BASE}/statistics`);
  if (!res.ok) throw await toApiError(res);
  return await readJson(res);
}

export interface NewsItem {
  id: number;
  title: string;
  // Sanitized server-side before storage — safe to render directly.
  body: string;
  createdDisplay: string;
}

export async function getNews(): Promise<NewsItem[]> {
  const res = await fetch(`${API_BASE}/news`);
  if (!res.ok) throw await toApiError(res);
  return await readJson(res);
}

export async function createNews(title: string, body: string): Promise<NewsItem> {
  const res = await fetch(`${API_BASE}/admin/news`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ title, body }),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function updateNews(id: number, title: string, body: string): Promise<NewsItem> {
  const res = await fetch(`${API_BASE}/admin/news/${id}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ title, body }),
  });
  if (!res.ok) throw await authedError(res);
  return await readJson(res);
}

export async function deleteNews(id: number): Promise<void> {
  const res = await fetch(`${API_BASE}/admin/news/${id}`, {
    method: 'DELETE',
    headers: authHeaders(),
  });
  if (!res.ok) throw await authedError(res);
}

/** Uploads a photo to embed in a news body; returns its relative "/photos/..." URL. */
export async function uploadNewsPhoto(file: File): Promise<string> {
  const form = new FormData();
  form.append('file', file, file.name);
  const res = await fetch(`${API_BASE}/admin/news/photos`, {
    method: 'POST',
    headers: authHeaders(),
    body: form,
  });
  if (!res.ok) throw await authedError(res);
  const result = await readJson<{ url: string }>(res);
  return result.url;
}

/** Uploads a standalone HTML document to embed in a news body; returns its relative "/embeds/..." URL. */
export async function uploadNewsEmbed(file: File): Promise<string> {
  const form = new FormData();
  form.append('file', file, file.name);
  const res = await fetch(`${API_BASE}/admin/news/embeds`, {
    method: 'POST',
    headers: authHeaders(),
    body: form,
  });
  if (!res.ok) throw await authedError(res);
  const result = await readJson<{ url: string }>(res);
  return result.url;
}

export async function lookupBird(params: {
  metalRing?: string;
  colourRingCode?: string;
  colourRingColour?: string;
  publicId?: string;
}): Promise<BirdLookupResponse> {
  const query = new URLSearchParams();
  if (params.publicId) query.set('publicId', params.publicId);
  if (params.metalRing) query.set('metalRing', params.metalRing);
  if (params.colourRingCode) query.set('colourRingCode', params.colourRingCode);
  if (params.colourRingColour) query.set('colourRingColour', params.colourRingColour);

  const res = await fetch(`${API_BASE}/birds/lookup?${query.toString()}`);
  if (!res.ok) throw await toApiError(res);
  return await readJson(res);
}

export type SubmitSightingBatchBird = Pick<
  SubmitSightingInput,
  'ring' | 'colour' | 'species' | 'status' | 'notes' | 'photos' | 'submissionId'
>;

// The date, location and observer are shared by every bird of a batch.
export type SubmitSightingBatchInput = Pick<
  SubmitSightingInput,
  'date' | 'lat' | 'lon' | 'observer' | 'email' | 'notifyOnFutureSightings'
> & { birds: SubmitSightingBatchBird[] };

export interface BatchSightingResult {
  // The bird's position in the batch that was sent.
  index: number;
  saved: boolean;
  spotId?: number | null;
  publicId?: string | null;
  // Why a bird was not saved.
  code?: string | null;
  message?: string | null;
}

export async function submitSightingBatch(
  input: SubmitSightingBatchInput,
): Promise<{ results: BatchSightingResult[] }> {
  const form = new FormData();
  form.append('Date', input.date);
  form.append('Latitude', String(input.lat));
  form.append('Longitude', String(input.lon));
  form.append('ObserverName', input.observer.trim());
  form.append('Email', input.email.trim());
  form.append('NotifyOnFutureSightings', String(input.notifyOnFutureSightings));
  form.append(
    'Birds',
    JSON.stringify(
      input.birds.map((bird) => ({
        submissionId: bird.submissionId,
        colourRingCode: bird.ring.trim(),
        ringColour: bird.colour.trim(),
        species: SPECIES_ENUM[bird.species],
        status: bird.status,
        notes: bird.notes.trim(),
      })),
    ),
  );
  // "Photos[n]" ties each photo to the n-th bird of the list above.
  input.birds.forEach((bird, index) => {
    for (const photo of bird.photos) {
      form.append(`Photos[${index}]`, photo, photo.name);
    }
  });

  const res = await fetch(`${API_BASE}/sightings/batch`, { method: 'POST', headers: submissionHeaders(), body: form });
  if (!res.ok) throw await submissionError(res);
  return await readJson(res);
}

export const SESSION_ENDED =
  'Your session has ended, so nothing was saved. Check your name and email below, or sign in again in a new tab, then save.';

function sessionEnded(): ApiError {
  clearToken();
  onSessionChange?.();
  return new ApiError(SESSION_ENDED, 401, {}, 'session_expired');
}

// Sends the token when there is one. A session that has run out stops the submission here, so
// that nothing is saved anonymously by surprise.
function submissionHeaders(): Record<string, string> {
  if (session !== null && !isAuthenticated()) throw sessionEnded();
  return authHeaders();
}

// Unlike other requests, a rejected token must not leave the page: the form is still filled in.
async function submissionError(res: Response): Promise<ApiError> {
  return res.status === 401 ? sessionEnded() : await toApiError(res);
}

export async function submitSighting(input: SubmitSightingInput): Promise<SubmitSightingResult> {
  const form = new FormData();
  form.append('ColourRingCode', input.ring.trim());
  form.append('RingColour', input.colour.trim());
  form.append('Status', input.status);
  form.append('Species', SPECIES_ENUM[input.species]);
  form.append('Date', input.date);
  form.append('Latitude', String(input.lat));
  form.append('Longitude', String(input.lon));
  form.append('ObserverName', input.observer.trim());
  form.append('Email', input.email.trim());
  form.append('Notes', input.notes.trim());
  form.append('NotifyOnFutureSightings', String(input.notifyOnFutureSightings));
  for (const photo of input.photos) {
    form.append('photos', photo, photo.name);
  }

  const res = await fetch(`${API_BASE}/sightings`, {
    method: 'POST',
    headers: {
      ...submissionHeaders(),
      ...(input.submissionId ? { 'Idempotency-Key': input.submissionId } : {}),
    },
    body: form,
  });
  if (!res.ok) throw await submissionError(res);
  return await readJson(res);
}

async function postAnonymous(path: string, body: unknown): Promise<Response> {
  const res = await fetch(`${API_BASE}${path}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  if (!res.ok) throw await submissionError(res);
  return res;
}

export async function register(input: { firstName: string; surname: string; email: string }): Promise<void> {
  await postAnonymous('/auth/register', input);
}

export async function forgotPassword(email: string): Promise<void> {
  await postAnonymous('/auth/forgot-password', { email });
}

export async function setPassword(linkToken: string, password: string): Promise<void> {
  const res = await postAnonymous('/auth/set-password', { token: linkToken, password });
  startSession(await readJson<LoginResult>(res));
}

async function authed(path: string, method = 'GET', body?: unknown): Promise<Response> {
  const res = await fetch(`${API_BASE}${path}`, {
    method,
    headers: { ...authHeaders(), ...(body === undefined ? {} : { 'Content-Type': 'application/json' }) },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!res.ok) throw await authedError(res);
  return res;
}

export interface Account {
  firstName: string;
  surname: string;
  email: string;
}

export async function getAccount(): Promise<Account> {
  return await readJson(await authed('/account'));
}

export async function updateAccountName(firstName: string, surname: string): Promise<void> {
  await authed('/account', 'PUT', { firstName, surname });
  if (token && session) setToken(token, expiryUtc, { ...session, firstName, surname });
}

// Changing the password ends every other session; the answer carries the one that replaces this.
export async function changePassword(currentPassword: string, newPassword: string): Promise<void> {
  // A session with more than a day left was started with "keep me signed in": it stays that way.
  const keepSignedIn = expiryUtc !== null && Date.parse(expiryUtc) - Date.now() > 24 * 60 * 60 * 1000;
  const res = await authed('/account/password', 'PUT', { currentPassword, newPassword, keepSignedIn });
  startSession(await readJson<LoginResult>(res));
}

export async function deleteAccount(password: string): Promise<void> {
  await authed('/account/delete', 'POST', { password });
  clearToken();
}

export interface HistoryItem {
  spotId: number;
  ring: string;
  birdPublicId: string | null;
  species: string | null;
  date: string;
  ts: string;
  placeName: string | null;
  isAlive: boolean;
  sentWithAccount: boolean;
}

export async function getHistory(): Promise<HistoryItem[]> {
  return await readJson(await authed('/account/history'));
}

export async function disownSighting(spotId: number): Promise<void> {
  await authed(`/account/history/${spotId}/email`, 'DELETE');
}

export interface AdminUser {
  id: string;
  firstName: string;
  surname: string;
  email: string;
  registeredAtUtc: string;
  lastLoginAtUtc: string | null;
  status: 'unconfirmed' | 'active' | 'banned';
  banReason: string | null;
  sightingCount: number;
  followedBirds: { ring: string; birdPublicId: string | null }[];
}

export async function getAdminUsers(): Promise<AdminUser[]> {
  return await readJson(await authed('/admin/users'));
}

export async function banUser(id: string, reason: string): Promise<void> {
  await authed(`/admin/users/${encodeURIComponent(id)}/ban`, 'POST', { reason: reason || null });
}

export async function unbanUser(id: string): Promise<void> {
  await authed(`/admin/users/${encodeURIComponent(id)}/unban`, 'POST');
}

export async function deleteUser(id: string): Promise<void> {
  await authed(`/admin/users/${encodeURIComponent(id)}`, 'DELETE');
}
