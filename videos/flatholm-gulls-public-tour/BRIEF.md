---
workflow: product-launch-video
flow: automation
storyboard: yes
message: "Spot a ringed gull, report it in seconds, and help 35+ years of seabird research"
destination: youtube
aspect: 1920x1080
language: es
audience: general public / external site visitor with no prior knowledge of the project
length: 35s
angle: you-can-help
language: en-GB
---

## Intent

A site tour / showcase for the public-facing side of flatholmgulls.com — the Flat Holm
Colour Ringing Project, a 35+-year volunteer seabird-ringing effort in the Bristol Channel,
Wales. The video is for an external visitor who has never heard of the project: someone who
might spot a colour-ringed gull on a beach or in a park. Tone: warm, inviting citizen-science
angle — "you can help" — not a corporate pitch. Show the real site as it works today, captured
live from the running local dev instance (not a public production capture). Admin/login/news
editing are explicitly out of scope.

## Assets

- Captured live from http://localhost:5173 (frontend) / http://localhost:5297 (API), seeded
  with fake demo data in the local flatholmgulls_test database — screens are the real
  application UI, not mockups.

## Customizations

- Count-up animation on key numbers (years of the project, number of re-sightings for a
  tracked bird).
- Animated map trace showing a bird's re-sighting route on `/bird/:ring`.

## Notes

- Show only public pages: `/` (Record a sighting form + Leaflet map), `/tracking` (search by
  ring code), `/bird/:ring` (individual bird record, map + history), `/statistics` (sightings
  by year, visitor countries, oldest gulls), `/about` (project story/photos).
- Do not show `/admin`, `/login`, or any news create/edit/delete controls.
- Demo ring code to use for the tracking → bird-record beat: colour ring "J64" (bird GJ1001,
  ringed 2013, 4 re-sightings, alive).
- All on-screen text must be in UK English (spelling/vocabulary), matching the real site's copy.
- Sketch revision (round 1): colours must match the real site's own palette from
  `capture/extracted/tokens.json` — cream `#E9DFCA`/`#FBF7EE` backgrounds, dark navy `#0D2430`
  gravity panels, ink `#16282F` body text, coral accent `#D8452A`, teal accent `#2F7D8F` — not
  the frame preset's auto-inverted dark-mode remix. Frame 3 (report-a-sighting demo) must show
  ALL form fields being filled in (ring code, species, date, ring colour, observer name, email,
  condition, notes/photos), not just a couple.
- Build revision (2026-08-23): discovered the site's captured `hero-*.png` / About-page image
  assets are mislabeled Leaflet map-tile crops, not real gull/volunteer photos — no such photos
  exist in the capture. Frame 1 (Hook) now uses a real ringed-gull photo the user supplied
  directly (`assets/ringed-gull-user-photo.jpg`, 500×333, a juvenile gull with a blue colour
  ring). Frame 6 (About) was reframed around the one real About-page image that does exist — the
  resighting-locations map crops — instead of fabricated volunteer photos.
