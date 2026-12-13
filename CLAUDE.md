# Flat Holm Gulls

Monorepo: `backend/` (.NET 10 API + MySQL), `frontend/` (website), `ios/` (SwiftUI app), `deploy/`.

## Launching the iOS app

When asked to run or relaunch the iOS app, follow these steps in order.

1. **Start the local backend first.** Debug builds talk to `http://localhost:5297`, never production
   (see `ios/FlatHolmGulls/Config/Debug.xcconfig`). Check with `curl -s http://localhost:5297/reference`;
   if it does not answer, run `backend/tools/run-local.sh` in the background (it creates and migrates
   the local `flatholmgulls_dev` MySQL database, loads demo data the first time, and starts the API).
   Needs the local MySQL (`brew services`) and .NET 10.
2. **Launch through Xcode, not `simctl`.** Xcode runs the app on the **iPhone 18 Pro** simulator and
   opens its window. Launching with `xcodebuild` + `simctl` on another device (e.g. iPhone 17) works
   but gives the user no visible window, because this Mac's Xcode has no standalone `Simulator.app`.
   Open the project with `open ios/FlatHolmGulls/FlatHolmGulls.xcodeproj`, then:

   ```
   osascript -e 'tell application "Xcode" to set d to active workspace document' \
             -e 'tell application "Xcode" to stop d' -e 'delay 3' \
             -e 'tell application "Xcode" to run d'
   ```
3. Confirm in the API log that the app made requests (`GET /reference`, ...).

Notes:
- Never point Debug at the production API: sightings submitted there are real records.
- Opening the project makes Xcode rewrite `project.pbxproj` with no real change. Restore it with
  `git checkout ios/FlatHolmGulls/FlatHolmGulls.xcodeproj/project.pbxproj` before committing.
- Release builds use `https://api.flatholmgulls.com`.
- The offline Privacy notice is generated from the website: after editing
  `frontend/src/pages/PrivacyPage.tsx`, run `python3 ios/Tools/generate-privacy.py` (same idea as
  `generate-about.py` for About).
