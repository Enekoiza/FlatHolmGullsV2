# Flat Holm Gulls — iOS app

A native SwiftUI app (iPhone and iPad, iOS 18+) for recording ringed-gull sightings. It talks to
the same API as the website (`POST /sightings`) and is built **offline first**: a sighting is saved
on the device straight away and uploaded in the background once there is a connection.

> The source files were written without access to Xcode, so they have not been compiled yet.
> Expect to fix a few compiler errors on the first build.

## How it works

| Part | Where | What it does |
|---|---|---|
| Outbox | `Outbox/PendingSighting.swift`, `OutboxFiles.swift` | SwiftData record per unsent sighting; photos are copied into the app's own storage. Deleted once the server accepts it. |
| Upload engine | `Outbox/UploadService.swift`, `BackgroundUploader.swift` | Sends one sighting at a time through a background `URLSession`, so uploads finish even when the app is suspended. |
| Retry rules | `Outbox/UploadResultClassifier.swift` | No connection: wait. 429: wait for `Retry-After`. 5xx or timeout: back off (30 s, doubling, max 1 h). 400/422: mark "needs attention". |
| No duplicates | `Outbox/SightingPayload.swift` | The sighting's id is sent as an `Idempotency-Key` header, so a retry after a lost reply returns the original result. Needs the backend change on this branch. |
| Form | `Features/SightingFormView.swift` | Same fields, order and wording as the website's `RecordPage`. |
| Dropdowns | `Reference/ReferenceStore.swift` | Species, status and ring colours from `GET /reference` and `GET /ring-colours`, cached for offline use. Nothing is hard-coded. |
| Theme | `Theme/` | The website's colours and fonts (tokens copied from `frontend/src/index.css`). |

Sightings are anonymous. The name and email are optional, and the "email me" opt-in reuses the
website's subscription system. Photos are converted to JPEG (the API rejects HEIC), resized to fit
5 MB, and stripped of EXIF data before upload.

## Setting up the Xcode project (once, on the Mac)

The project file is not in the repo because `.pbxproj` files are fragile to write by hand.

1. In Xcode: **File ▸ New ▸ Project ▸ iOS ▸ App**.
   - Product name `FlatHolmGulls`, interface **SwiftUI**, language **Swift**, storage **None**,
     testing system **Swift Testing**.
   - Save it in `ios/FlatHolmGulls/`, so the generated `FlatHolmGulls.xcodeproj` sits beside this
     folder's `FlatHolmGulls/` sources. (Let Xcode write into the existing folder.)
2. Delete the generated `FlatHolmGullsApp.swift`, `ContentView.swift` and the test file Xcode made.
3. Drag the existing `FlatHolmGulls/` source folder into the app target and the
   `FlatHolmGullsTests/` folder into the test target (tick "Create folder references" off, "Add to
   targets" on).
4. Target settings:
   - **Minimum deployments**: iOS 18.0. Supported destinations: iPhone and iPad.
   - **Build Settings ▸ Info.plist File**: `FlatHolmGulls/Info.plist` (keep *Generate Info.plist
     File* on; Xcode merges the two).
   - **Project ▸ Info ▸ Configurations**: set Debug to `Config/Debug.xcconfig` and Release to
     `Config/Release.xcconfig`.
   - Confirm `PrivacyInfo.xcprivacy` is a member of the app target.
5. Set your Team and bundle identifier under **Signing & Capabilities**. No capabilities are needed.
6. Fonts (optional but recommended): download **Public Sans**, **Spectral** and **IBM Plex Mono**
   (SIL Open Font Licence) from Google Fonts and add the `.ttf` files named in `Info.plist` to the
   app target. Without them the app falls back to the system font.

## Running it

- **Simulator**: start the API locally (`dotnet run --project backend/src/Api`, port 5297).
  Debug builds use `http://localhost:5297`.
- **Real iPhone**: `localhost` is the phone itself. Put your Mac's address in
  `Config/Debug.xcconfig` (for example `http:/$()/192.168.1.20:5297`) and make sure the API listens
  on that address. The `/$()/` is needed because `//` starts a comment in an `.xcconfig`.
- **Tests**: ⌘U, or
  `xcodebuild test -scheme FlatHolmGulls -destination 'platform=iOS Simulator,name=iPhone 16'`.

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
