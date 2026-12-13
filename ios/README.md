# Flat Holm Gulls — iOS app

A native SwiftUI app (iPhone and iPad, iOS 18+) for recording ringed-gull sightings. It talks to
the same API as the website (`POST /sightings`) and is built **offline first**: a sighting is saved
on the device straight away and uploaded in the background once there is a connection.

## How it works

| Part | Where | What it does |
|---|---|---|
| Outbox | `Outbox/PendingSighting.swift`, `OutboxFiles.swift` | SwiftData record per sighting; photos are copied into the app's own storage. Once the server confirms it, the record stays as history and the photos are deleted. |
| Upload engine | `Outbox/UploadService.swift`, `BackgroundUploader.swift` | Sends one sighting at a time through a background `URLSession`, so uploads finish even when the app is suspended. |
| Retry rules | `Outbox/UploadResultClassifier.swift` | No connection or unreachable server: keep it and retry (30 s, or at once when the network returns or the app is opened). 429: wait for `Retry-After`. 5xx or timeout: back off (30 s, doubling, max 1 h). 400/422: mark "needs attention". |
| No duplicates | `Outbox/SightingPayload.swift` | The sighting's submission key (replaced only after the server reports it was used for different details) is sent as an `Idempotency-Key` header, so a retry after a lost reply returns the original result. The day sent is fixed when the sighting is saved, so a change of time zone does not alter a retry. Needs the backend change on this branch. |
| Form | `Features/SightingFormView.swift` | Same fields, order and wording as the website's `RecordPage`. |
| Dropdowns | `Reference/ReferenceStore.swift` | Species, status and ring colours from `GET /reference` and `GET /ring-colours`, cached for offline use. Nothing is hard-coded. |
| Theme | `Theme/` | The website's colours and fonts (tokens copied from `frontend/src/index.css`). |

Sightings are anonymous. The name and email are optional, and the "email me" opt-in reuses the
website's subscription system. Photos are converted to JPEG (the API rejects HEIC), resized to fit
5 MB, and stripped of EXIF data before upload.

## Other sections

The website's public menu appears as tabs (`Features/Sections/`): **Tracking** (ring lookup, map,
history, photos, PDF/Excel download), **News** and **Statistics** load from the API and need a
connection. **About** ships inside the app; after editing the website's `AboutPage.tsx`, run
`python3 ios/Tools/generate-about.py`. Login and administration are website only.

## Opening the project

Open `FlatHolmGulls/FlatHolmGulls.xcodeproj` (Xcode 26 or later; the app runs on iOS 18+). The
source folders are synchronised, so new files are picked up automatically.

- For a real device, choose your Team under **Signing & Capabilities**. No capabilities are needed.
- Fonts: **Public Sans**, **Spectral** and **IBM Plex Mono** ship in
  `FlatHolmGulls/Resources/Fonts/` with their licences (SIL Open Font Licence). A new weight needs
  its `.ttf` there and an entry under `UIAppFonts` in `Info.plist`.

## Running it

- **API**: Debug builds use the API on your Mac, `http://localhost:5297` (Simulator only), so
  sightings submitted while developing stay in a local database. Start it first with
  `backend/tools/run-local.sh` (needs a local MySQL and .NET 10; it creates `flatholmgulls_dev`
  and loads demo data). Release builds use `https://api.flatholmgulls.com`: those are real
  records. To test on a real device, put your Mac's LAN address in `Config/Debug.xcconfig`.
- **Tests**: ⌘U, or
  `xcodebuild test -scheme FlatHolmGulls -destination 'platform=iOS Simulator,name=iPhone 17'`.

## Checking the offline behaviour by hand

Background uploads only behave realistically on a real device.

1. Turn on airplane mode. Record a sighting with a photo. The home screen shows "1 sighting waiting
   to upload".
2. Force-quit the app, turn airplane mode off, wait a minute. The upload should complete without
   opening the app again; open it and the "uploaded" banner (or an empty queue) confirms it.
3. Record a sighting with a ring that does not exist: it should end up as **Needs attention** with
   the server's message, and *Edit* / *Try again* should work.
4. Record several sightings offline, then reconnect: they upload one by one, about 6 seconds apart.

## Before submitting to the App Store

- Check the website's `/privacy` page covers app users (email, name, location, photos).
- Fill in the App Store privacy labels to match `PrivacyInfo.xcprivacy`.
- Run **Product ▸ Archive ▸ Generate Privacy Report** and compare it with the manifest.
- Decide the seller identity (individual or organisation) when enrolling in the Apple Developer
  Program: it is shown publicly on the App Store.
