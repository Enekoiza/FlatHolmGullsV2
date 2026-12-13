# Flat Holm Gulls

Monorepo: `backend/` (.NET 10 API + MySQL), `frontend/` (website), `ios/` (SwiftUI app), `deploy/`.

## Launching the iOS app

When asked to run or relaunch the iOS app, follow these steps in order.

1. **The local backend must be running.** Debug builds talk to `http://localhost:5297`, never production
   (see `ios/FlatHolmGulls/Config/Debug.xcconfig`). Check with `curl -s http://localhost:5297/reference`.
   The user starts the backend with one of their own skills; if it does not answer, tell the user.
2. **Launch through Xcode, not `simctl`.** Running the scheme from Xcode starts the app on the
   simulator Xcode has selected and opens a visible Simulator window. Launching with `xcodebuild` +
   `simctl` can install and run the app but may leave the user with no visible window. To see which
   simulators exist, use `xcrun simctl list devices available`.
   Open the project with `open ios/FlatHolmGulls/FlatHolmGulls.xcodeproj`, then:

   ```
   osascript -e 'tell application "Xcode" to set d to active workspace document' \
             -e 'tell application "Xcode" to stop d' -e 'delay 3' \
             -e 'tell application "Xcode" to run d'
   ```
3. Confirm in the API log that the app made requests (`GET /reference`, ...).

Notes:
- Never point Debug at the production API: sightings submitted there are real records.
- Opening the project can make Xcode rewrite `project.pbxproj` with no real change. Before committing,
  check `git diff ios/FlatHolmGulls/FlatHolmGulls.xcodeproj/project.pbxproj`. Restore it with
  `git checkout -- <that path>` only if the diff is purely Xcode's reformatting. Keep any real change,
  such as new targets, files or build settings.
- Release builds use `https://api.flatholmgulls.com`.
- The offline Privacy notice is generated from the website: after editing
  `frontend/src/pages/PrivacyPage.tsx`, run `python3 ios/Tools/generate-privacy.py` (same idea as
  `generate-about.py` for About).
