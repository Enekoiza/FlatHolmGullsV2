# Flat Holm Gulls — Backend

A .NET 10 Web API for recording ringed-gull sightings from Flat Holm island. It runs against an
**existing MySQL 8.0 database** (the database is the source of truth and is never altered by the
application — there are no EF Core migrations and `EnsureCreated` is never called).

## Features

| Endpoint | Auth | Purpose |
|---|---|---|
| `POST /auth/login` | anonymous | Validate credentials against ASP.NET Core Identity and return a JWT. |
| `GET /reference` | anonymous | Allowed **Status** and **Species** values for dropdowns (RingColour is free text for now). |
| `POST /sightings` | anonymous | Submit a sighting (`multipart/form-data`) with one or more photos. Rate-limited. Send an optional `Idempotency-Key: <guid>` header so a retried request returns the original result instead of creating a duplicate (a non-GUID value is a 400). Reusing a key with different details is rejected with 422 `idempotency_key_reused` (compared with the details as originally submitted, so later admin edits do not affect retries). Retrying a sighting an administrator has deleted is rejected with 422 `submission_deleted`. |
| `GET /birds/documents?publicId=…&publicId=…&format=pdf\|xlsx` | anonymous | The data of up to 50 birds in one PDF or Excel file. |
| `GET /birds/lookup?metalRing=…` **or** `?colourRingCode=…` | anonymous | Bird details + sighting history (newest first) + photos. |
| `GET /photos/{name}` | anonymous | Download a stored sighting photo. |

JWT bearer authentication is fully wired so future admin endpoints can use `[Authorize]`, but none
of the endpoints above require a token today.

## Architecture (Clean Architecture)

```
src/
  Domain/          Entities mapped to existing tables, enums. No dependencies.
  Application/     MediatR commands/queries + handlers, FluentValidation validators,
                   a validation pipeline behaviour, DTOs (sealed records), ports (interfaces).
  Infrastructure/  EF Core (Pomelo/MySQL), Identity, JWT, filesystem photo storage, audit logger, DI.
  Shared/          Cross-cutting primitives: stable error codes, en-GB formatting.
  Api/             Minimal API endpoints, JWT/CORS/rate limiting, ProblemDetails, Serilog.
```

Dependency rule: `Api → Infrastructure → Application → Domain`. Each layer exposes a DI extension
(`AddApplication()`, `AddInfrastructure(config)`).

## Prerequisites

- **.NET 10 SDK**
- An existing **MySQL 8.0** database with the `birdbto`, `spotlog`, `photo`, `auditlogs` and
  `aspnet*` (ASP.NET Core Identity) tables.

## Configuration

All settings live in `src/Api/appsettings.json` (placeholders) with local overrides in
`appsettings.Development.json`. Never commit real secrets — use user-secrets or the deployment
pipeline.

| Key | Meaning |
|---|---|
| `ConnectionStrings:FlatHolmGulls` | MySQL connection string. `ConvertZeroDateTime=true` is forced in `Infrastructure.DependencyInjection` regardless of what's configured here — the pre-existing production database has legacy `0000-00-00` datetimes that would otherwise crash any read that touches them. Don't add or override it in `api.env`; it's a no-op there. |
| `Jwt:Issuer` / `Jwt:Audience` | JWT issuer/audience. |
| `Jwt:SigningKey` | Symmetric signing key (**secret**, 32+ chars). |
| `Jwt:ExpiryMinutes` | Token lifetime. |
| `PhotoStorage:RootPath` | Filesystem directory where photos are written (only the file name is stored in the DB). Must be an absolute path outside the app's own directory — the API refuses to start otherwise (see `deploy/README.md`). In Development, when no absolute path is configured, it defaults to `backend/.local-storage/photos` (git-ignored), so the API starts the same on Windows, macOS and Linux; set `PhotoStorage__RootPath` (or user-secrets) to use another location. Machines that relied on the old `D:/TestPhotos` / `D:/TestEmbeds` folders (no longer in `appsettings.Development.json`) now use `.local-storage` as well: copy the old files across, or point `PhotoStorage__RootPath` / `EmbedStorage__RootPath` at the old folders, otherwise photos and embeds already referenced in the local database return 404. The default is only applied when `FlatHolmGulls.slnx` is found above the content root (it is not, for example, in a published build run as Development); then the usual startup error asks for absolute paths. The effective default paths are logged at startup. |
| `EmbedStorage:RootPath` | Filesystem directory where uploaded news HTML embeds (e.g. a standalone map) are written. Same absolute-path requirement and Development default (`backend/.local-storage/embeds`) as `PhotoStorage:RootPath`. |
| `Upload:AllowedContentTypes` | Permitted image content types (default `image/jpeg`, `image/png`, `image/webp`). |
| `Upload:MaxFileSizeBytes` | Per-file size limit (default 5 MB). |
| `Upload:MaxFileCount` | Maximum photos per sighting (default 5). |
| `Upload:MaxBatchSizeBytes` | Combined photo size limit for one `POST /sightings/batch` (default 100 MB). A batch holds at most 50 gulls. |
| `Upload:RequireAtLeastOne` | Whether at least one photo is required (default `true`). |
| `Resend:MaxEmailsPerSecond` | Most email send attempts per second made by the in-memory queue (default 2). A 429 from Resend is retried after 2, 10 and 30 seconds. A batch sends each active admin recipient one summary email instead of one per gull. |
| `Cors:AllowedOrigins` | SPA origins allowed by CORS. |
| `RateLimiting:PermitLimit` / `WindowSeconds` / `QueueLimit` | Fixed-window rate limit on requests to `POST /sightings` and `POST /sightings/batch` (one count shared by both), per client IP. |
| `RateLimiting:SightingBatches:PermitLimit` / `WindowSeconds` | Gulls one client IP can send through `POST /sightings/batch` per window (default 100 per 60 s). Every gull counts, saved or not; a batch that does not fit is rejected whole. |
| `Serilog` | Serilog sinks (console + rolling file). |

## Run

```bash
# from backend/
dotnet build
dotnet run --project src/Api
#   HTTP:   http://localhost:5297
```

Set the connection string first (in `appsettings.Development.json` or user-secrets):

```bash
dotnet user-secrets --project src/Api set "ConnectionStrings:FlatHolmGulls" "Server=…;Database=…;User Id=…;Password=…;"
```

## Example requests

```bash
# Reference data
curl http://localhost:5297/reference

# Lookup by colour ring code
curl "http://localhost:5297/birds/lookup?colourRingCode=ABC"

# Submit a sighting (multipart)
curl -X POST http://localhost:5297/sightings \
  -F ColourRingCode=ABC -F RingColour=White -F Status=Alive \
  -F Species=HerringGull -F Date=2026-06-30 \
  -F Latitude=51.3800000 -F Longitude=-3.2600000 \
  -F Photos=@gull1.jpg -F Photos=@gull2.jpg
```

If the colour ring code does not match a known bird, nothing is inserted and the API returns
**422** with `code: "colour_ring_not_found"` and a friendly en-GB message.

## Errors

All errors are RFC 7807 **ProblemDetails** with a stable machine-readable `code` extension
(`validation_failed`, `colour_ring_not_found`, `bird_not_found`, `invalid_credentials`,
`unexpected_error`). Validation failures also include a field-keyed `errors` object.

## Assumptions

1. **Photo storage & serving** — photos are written to a filesystem directory (`PhotoStorage:RootPath`)
   with a generated, unique, storage-safe name (`yyyyMMddHHmmss_{guid}.{ext}`); only that name is
   stored in `photo.PhotoName`. Photos are served by a dedicated `GET /photos/{name}` endpoint
   (path-traversal-guarded), and lookup responses expose a relative `/photos/{name}` URL.
2. **Connection string name** — `ConnectionStrings:FlatHolmGulls`.
3. **`spotlog.Ts`** stores the submitted date at **00:00 UTC**; `SubmissionTs` is `DateTime.UtcNow`.
   `Email`, `Age`, `GridRef`, `PlaceName` are left null (not derivable from the request).
4. **MetalRing resolution** — a bird is matched on `ColourRingCode` **and** `ColourRingColour`.
   If several birds share that combination, the most recently ringed (`birdbto.Ts` desc) is chosen.
   `Species` is captured and validated but not used to match or stored (there is no species column
   on `spotlog`).
5. **RingColour** is required free text (max 20 chars). `GET /reference` returns an empty
   `ringColours` list until a fixed set is agreed; swapping to a constrained enum later is isolated
   to the Domain enums + validator.
6. **Date input** accepts `yyyy-MM-dd` (HTML date input) or `dd/MM/yyyy` (en-GB). Formatted date
   output is en-GB `dd/MM/yyyy`.
7. **Identity** is wired with `AddIdentityCore` + `AddEntityFrameworkStores` (not `AddIdentity`),
   because authentication is stateless JWT — the cookie/sign-in machinery of `AddIdentity` is not
   needed. Login supports either email or username. No registration endpoint is exposed.
8. **Auditing** — a MediatR pipeline behaviour writes an entry to `auditlogs` after each successful
   command (login, sighting submission); read queries are not audited. A failed spreadsheet import
   is also recorded (`Type = 'ImportFailed'`) with the file name and the reason. The cause of an
   unreadable workbook is recorded by exception type only, except the fixed "missing part" message;
   unexpected errors record only the exception type, and for a sightings import the entry also warns
   that some rows may already have been saved. Requests rejected before the import starts (no
   file, not multipart, too large, malformed `mapping` JSON) are not audited, because nothing was
   imported; they appear only in the application log. Audit failures never break the request.
9. **Lookup by colour ring code may match multiple birds**; the response is therefore a list of
   birds, each with its own details, history and photos.

## Package versions — note

- **Pomelo.EntityFrameworkCore.MySql** has no EF Core 10 build yet, so the EF stack
  (EF Core, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`) is pinned to **9.0.x** while the
  app targets **net10.0**; the ASP.NET Core layer (JWT) is on 10.0.x. Bump the EF stack to
  10.x once Pomelo ships an EF Core 10 release.
- **MediatR** is pinned to **12.5.0** (the last Apache-2.0 release); 13+ requires a commercial licence.
```
