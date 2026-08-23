---
format: 1920x1080
duration: 40s
message: Spot a ringed gull, report it in seconds, and help 35+ years of seabird research
arc: Demo Loop — hook -> product intro -> demo cycle 1 -> demo cycle 2 -> proof -> CTA
audience: general public / external site visitor with no prior knowledge of the project
mode: collaborative
music: none
---

## Video direction

- **Palette** (from `frame.md`, corrected to the real site): cream `#E9DFCA` / `#FBF7EE` grounds for content beats (Frames 2, 3, 4, 6); dark navy `#0D2430` grounds for gravity beats (Frames 1, 5, 7 — hook / proof / CTA). Ink `#16282F` for body text on cream; cream on navy. Accent coral `#D8452A` for emphasis words, stats, and the primary CTA. Teal `#2F7D8F` for mono chrome/labels only — never body copy.
- **Motion grammar**: `power3` long-tail settles everywhere; no bounce/overshoot. This video is silent (no voiceover) — each Scene's reveal is paced to its own on-screen cue (a headline word group, a listed field, a KPI landing) instead of a spoken line, following the same anti-front-load discipline: nothing dumps at t=0, each further piece reveals on its own beat across the back ~50% of the frame.
- **Rhythm**: Frame 2 (intro) and Frame 6 (about) are the held/breather beats — calm, near-still title cards. Frames 3, 4, 5 carry the busiest sequential reveals (form fields filling in, KPI count-ups, chart bars) since they carry the demo/proof weight.
- **Negative list**: no slideshow dump; no lazy breathing or back-half pan/push; no bouncy easing; no real browser chrome (address bar, scrollbars) — only the real captured page content; no infinite/looping motion; the only "cursor" on screen is the one synthetic cursor dot in Frame 3/4, never a live mouse recording.

## Frame 1 — Hook

- scene: A gull banks low over grey Bristol-Channel water, a flash of its colour ring catching the eye; bold on-screen line asks the viewer if they've ever seen one
- voiceover:
- duration: 4s
- transition_in: cut
- status: animated
- src: compositions/frames/01-hook.html
- type: hook
- persuasion: Pain validation
- beat: curiosity
- blueprint: kinetic-type-beats
- asset_candidates: assets/ringed-gull-user-photo.jpg — real photo of a juvenile gull with a blue colour ring, supplied by the user (the site's own captured "hero-*.png" files were discovered to be mislabeled Leaflet map tiles, not gull photos, and were dropped)

narrativeRole: Stop the scroll with a direct question the viewer can personally answer.
keyMessage: You may already have seen one of these birds.

- blueprint: kinetic-type-beats (Adapt)
- focal: assets/about/hero-2.png
- roles: hero-2 = background (dim ~35%)
- sfx: soft riser

Adapt: keep the word-beat-lands-on-a-backdrop signature; the "product" here is a real gull photo, not a UI.
Scene 1 (0.0–1.6s): dark navy ground; the real ringed-gull photo (a juvenile gull with a blue colour ring, walking) fades in as a dimmed (~35%) background, framed rather than crudely stretched (the source is 500×333 — cover-fit with the ring leg kept in frame, not upscaled edge-to-edge at full clarity). Camera holds static — no push yet.
Scene 2 (1.6–2.8s): "Ever spotted" lands upper-left via per-word staggered reveal, long-tail settle (`dynamic-content-sequencing`).
Scene 3 (2.8–4.0s): "a ringed gull?" (coral accent) lands beneath on its own beat, same per-word reveal; holds to the cut — at most subtle jitter (`sine-wave-loop`).

## Frame 2 — Product intro

- scene: Wordmark and one-line promise assemble over a calm cream backdrop, then dissolves into the live homepage
- voiceover:
- duration: 4s
- transition_in: crossfade
- status: animated
- src: compositions/frames/02-intro.html
- type: product_intro
- persuasion: Authority by association
- beat: clarity
- blueprint: titlecard-reveal
- asset_candidates: assets/svgs/logo-52d87d6e.svg — site wordmark/logo; screenshots/full-page.png — home page real capture

narrativeRole: Name the project and its mission in one breath before showing the tool.
keyMessage: Flat Holm Gulls turns every sighting into science.

- blueprint: titlecard-reveal (Reproduce)
- focal: assets/svgs/logo-52d87d6e.svg
- roles: logo-52d87d6e = cutout

Reproduce: near-still title prelude — wordmark, then one calm claim.
Scene 1 (0.0–2.0s): cream ground; the wordmark "FLAT HOLM GULLS" enters centered via a smooth long-tail spring-pop settle (`spring-pop-entrance`, no overshoot). Camera holds.
Scene 2 (2.0–4.0s): "Every sighting becomes science." reveals beneath via per-word staggered reveal (`dynamic-content-sequencing`); settles and holds still — this is a deliberate breather beat.

## Frame 3 — Demo: report a sighting

- scene: Cursor fills in every field of the "Record a sighting" form in turn — colour ring code, species, date seen, ring colour, observer name, email, bird condition, notes — then drops a pin on the Leaflet map and hits Save
- voiceover:
- duration: 9s
- transition_in: crossfade
- status: animated
- src: compositions/frames/03-record.html
- type: feature_showcase
- persuasion: Friction reduction
- beat: ease
- blueprint: cursor-ui-demo
- asset_candidates: screenshots/full-page.png — home "Record a sighting" real capture, form + map

narrativeRole: Prove the core action anyone can take is fast, complete, and requires no login.
keyMessage: Anyone can log a full sighting report in seconds — no account needed.

- blueprint: cursor-ui-demo (Adapt)
- focal: screenshots/full-page.png
- roles: full-page = background (real capture, cropped to the form column); cursor-dot = cutout (synthetic)
- sfx: soft click x2

Adapt: the surface is a real static capture (not a live DOM), so a synthetic cursor dot animates over the fixed screenshot while a field checklist reveals in step, instead of driving an actual click-through.
Scene 1 (0.0–1.0s): headline "Report a sighting in seconds" enters upper-left; the real "Record a sighting" capture crops in on the left two-thirds, full form + map visible.
Scene 2 (1.0–7.0s): the cursor dot hops field to field on the real capture in sync with the field checklist revealing one line at a time on the right (`per-word staggered reveal` per line): Colour ring code → Species & date seen → Ring colour → Observer name & email → Bird condition & notes. Each landed line gets a brief keyword-glow (`asr-keyword-glow`) as the cursor reaches its field.
Scene 3 (7.0–9.0s): "Pin dropped on the map" lands last as the cursor moves to the map region and a pin drops; holds on the completed form — subtle jitter only.

## Frame 4 — Demo: track a bird

- scene: Type a ring code into the tracking search, cut to the bird's record page; the map animates a traced route through its re-sighting history while the year-ringed and re-sighting counts count up
- voiceover:
- duration: 8s
- transition_in: crossfade
- status: animated
- src: compositions/frames/04-track.html
- type: feature_showcase
- persuasion: Show-don't-tell proof
- beat: intrigue
- blueprint: device-surface-showcase
- asset_candidates: screenshots/tracking/full-page.png — tracking search real capture; screenshots/bird/full-page.png — individual bird record real capture, map + history

narrativeRole: Show that one report becomes part of a living life-history record.
keyMessage: Every sighting adds another chapter to a bird's story.

- blueprint: device-surface-showcase (Adapt)
- focal: screenshots/bird/full-page.png
- roles: tracking-screenshot = supporting (Scene 1); bird-record-screenshot = background hero (Scene 2+); route-trace = cutout (synthetic SVG overlay)

Adapt: a two-screen stepwise flow across real captures instead of a single interactive surface; the route trace is a synthetic SVG overlay on top of the real map screenshot (the pin markers are real, the connecting line is drawn).
Scene 1 (0.0–3.0s): headline "Follow one bird's story" enters; the real `/tracking` capture cuts in, a synthetic cursor types "J64" into the visible search field.
Scene 2 (3.0–6.0s): zoom-through cut (`cut-catalog.md`) into the real bird-record capture; an SVG route line self-draws (`svg-path-draw`) connecting the real pin markers across the map, oldest to most recent.
Scene 3 (6.0–8.0s): the two KPIs count up in sequence via value-scaled counter (`counting-dynamic-scale`) — {0→4} re-sightings first, then {0→13} years in the wild — each landing on its own beat; holds once both have resolved.

## Frame 5 — Proof: the numbers

- scene: Statistics page charts animate in — sightings-per-year bars rise, reporter-country bars fill, the oldest-gull years-tracked bar count up
- voiceover:
- duration: 6s
- transition_in: zoom-through
- status: animated
- src: compositions/frames/05-stats.html
- type: social_proof
- persuasion: Statistical proof
- beat: confidence
- blueprint: dataviz-countup
- asset_candidates: screenshots/statistics/full-page.png — statistics charts real capture

narrativeRole: Back the personal story with the scale of the whole project.
keyMessage: Thirty-five-plus years of data, built one sighting at a time.

- blueprint: dataviz-countup (Reproduce)
- focal: screenshots/statistics/full-page.png
- roles: statistics-screenshot = supporting (real capture); kpi-figure = cutout hero

Reproduce: a cold-open counter burst landing on one dominant stat, the real charts arriving as its proof.
Scene 1 (0.0–1.5s): dark navy ground; headline "35+ years of data, one sighting at a time" enters.
Scene 2 (1.5–4.0s): the "35+" KPI counts up 0→35 via value-scaled counter (`counting-dynamic-scale`), font size escalating with the value; as it lands, the real `/statistics` capture cuts in beside it, revealing the sightings-by-year bars, reporter-country bars, and oldest-gull chart.
Scene 3 (4.0–6.0s): holds on the resolved stat + chart — subtle jitter only, no back-half pan.

## Frame 6 — The project behind it

- scene: A slow pan across the real resighting-locations map from the About page — colour-ringed Flat Holm gulls have been reported across Europe and North Africa — with a short line naming the project's international reach
- voiceover:
- duration: 5s
- transition_in: crossfade
- status: animated
- src: compositions/frames/06-about.html
- type: benefit_highlight
- persuasion: Authority by association
- beat: aspiration
- blueprint: camera-journey
- asset_candidates: assets/colour-ring-re-sightings-logged-in-2025.png — real resighting-locations map crop (Central Europe); assets/image-4.png — real resighting-locations map crop (Eastern Europe)

narrativeRole: Give the data scale and reach before the ask — real geography, not a claim.
keyMessage: Flat Holm's ringed gulls have been resighted right across Europe and North Africa.

Revision note (2026-08-23): the originally planned "volunteers ringing chicks" photos do not exist in
the site's capture — the only real About-page imagery is crops of the resighting-locations Leaflet
map. Reframed this beat around that real map rather than fabricating a photo that doesn't exist.

- blueprint: camera-journey (Adapt, sub-shape B — cursorless flight)
- focal: assets/colour-ring-re-sightings-logged-in-2025.png
- roles: colour-ring-re-sightings-logged-in-2025 = background hero (real map crop); image-4 = supporting (real map crop, second region)

Adapt: a single slow push over the real resighting-locations map instead of a multi-leg flight — keeps the cursorless, cinematic camera-as-storyteller signature at a scale that fits 5s.
Scene 1 (0.0–2.5s): the real resighting-locations map crop cuts in full-bleed; a slow push begins on the frame root (`multi-phase-camera`), front-half only.
Scene 2 (2.5–5.0s): the headline "Reported across Europe and North Africa" reveals via per-word staggered reveal over the map; the push settles to stillness exactly as the headline resolves — no back-half re-push, per the motion doctrine.

## Frame 7 — CTA

- scene: The logo locks up with the site URL and one direct closing line inviting the viewer to report what they see
- voiceover:
- duration: 4s
- transition_in: crossfade
- status: animated
- src: compositions/frames/07-cta.html
- type: cta
- persuasion: Risk reversal
- beat: motivation
- blueprint: logo-assemble-lockup
- asset_candidates: assets/svgs/logo-52d87d6e.svg — site wordmark/logo

narrativeRole: Turn curiosity into the one concrete action — go report a sighting.
keyMessage: Spot a ring? Report it in seconds at flatholmgulls.com.

- blueprint: logo-assemble-lockup (Reproduce)
- focal: assets/svgs/logo-52d87d6e.svg
- roles: logo-52d87d6e = cutout

Reproduce: wordless premium sting — the mark assembles, then the lockup completes with the CTA and URL.
Scene 1 (0.0–1.0s): dark navy ground; the monogram circle draws itself in via SVG self-draw (`svg-path-draw`).
Scene 2 (1.0–2.0s): the wordmark "FLAT HOLM GULLS" settles beneath via a smooth long-tail spring-pop (`spring-pop-entrance`, no overshoot).
Scene 3 (2.0–3.0s): "Spotted a ring? Report it in seconds." reveals via per-word staggered reveal.
Scene 4 (3.0–4.0s): the URL "flatholmgulls.com" resolves last and holds to the final frame — this frame's exit is a real exit (no further transition follows).
