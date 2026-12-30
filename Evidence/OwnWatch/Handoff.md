# OwnWatch — Flight rival captain

**Integrated into the browser source only.** From a cold menu: Join crew → Berth → Captain a rival ship. The crew row appears immediately under Berth in place of the numbered field. Default 4, range 3–12 including the captain, 4+ advised. The active tab remains Join crew. Tab reaches Remove hand, Add hand, then Join voyage; Shift+Tab reverses this. Use Enter or Space on the buttons.

## Changed files

- `Playtest/src/index.html` — one labelled crew group, two named non-submit buttons and an accessible count. Home slot beside Callsign; rival slot after Berth.
- `Playtest/src/flight.js` — move the existing group only for `mode==='join'` and `#join.value==='0'`; restore it at home otherwise. Rival hint keeps the 90 s host-time priority; rival loading text no longer says “your captain”. The numbered warning, validation, all modes/options, crew clamp, form state and `start` payload construction are unchanged.
- `Playtest/src/style.css` — share the numbered row's spacing and type rules, with rival-specific focus, type floors and short-screen header/wordmark adjustments.
- `Tests/OwnWatch/check.mjs`, `offline.mjs`, `related.mjs` — browser tests, private source runner and private neighbouring-suite runner.
- `Evidence/OwnWatch/` — this handoff, `red/` (audit and one original screenshot), `source/` (audit and 11 current screenshots), `related.json`, `comparison.json`, `fixtures.json`, `finish-page.diff`, `harbour-flow.diff`, `private-card.diff`. Disposable copies and browser profiles removed. No outside test files changed.

## Reproduce from `D:/space pirates`

```text
node --test Tests/OwnWatch/check.mjs
node Tests/OwnWatch/related.mjs
```

Use installed locked Playtest dependencies and local Chrome. The runner checks dependency versions, copies the source graph and relative art inputs privately, bundles using esbuild in memory and checks the HTML, CSS and JavaScript response hashes. Browser contexts are offline, use the real DOM, controls, fonts and portraits, and emulate only the far side of the local Flight socket. The synthetic private field is checked in the page, discarded before recording orders and blank for screenshots. The commands refresh `source/` and `related.json`; the RED, comparison and patch-rehearsal evidence are historical snapshots for the hashes below.

## Results

- **RED first:** original menu failed “Captain a rival ship must expose the crew stepper without leaving Join crew”. See `red/wide-rival.png` and `red/audit.json`. No order was sent before that assertion.
- **GREEN:** 5/5 passed, no skips. Chrome 159.0.8154.113 emitted 19 verified `start` orders and matching stops, including 14 `mode: 'join', join: 0` starts covering every integer 3–12. Both limits held on extra presses. Verified keyboard focus and held keys, accessible role/name, no stray submits, retained name/address/port/private field/hull/raid/crew, host and solo, host's crew, invalid and maximum numbered IDs, cancel, connection loss and a refused host berth followed by a rival retry. One deliberately injected no-host refusal matched its expected diagnostic; zero unexpected errors, requests or real sockets. This is client order and UI proof, not server acceptance or a timed server-side reclaim test.
- **74 distinct viewport pairs:** maximum rival minus numbered form height **0 CSS px**. No rival control clipping, blocked hit points or overlapping title/note in the tested set. Cold images: `source/wide-rival.png` (1440×900, 4/12), `source/narrow-rival-12.png` (390×844, keyboard ring), `source/compact-rival-12.png` (800×520). Also see `source/rival-320x568.png`, `rival-640x360.png`, `rival-854x480.png`, `rival-800x800.png`, `rival-2560x671.png` and `wide-{solo,host-crew,numbered}.png`. Per-viewport geometry, sanitized order records and all screenshot digests are in `source/audit.json`.
- **Before/after control:** separately replayed the original and final source with both private bundles and all six input hashes matching the RED and GREEN audits. Compared the same 15 control/group rectangles across Solo, Host, host's crew and numbered join: all 296 mode/viewport sets matched exactly. All 74 numbered geometry/hit measurements also matched. **Pre-existing:** numbered Launch was blocked at 812×375, 667×375 and 640×360 on both versions. Other numbered notes can extend into the vertical band of the vessel divider. Not changed here; rival Launch is clear at all three. See `comparison.json`.
- **Neighbouring suites:** PanelKeys 12/12, FlightFocus 22/22, LinkRecovery 16/16, RadioFlush 8/8 (58 passed, no failures/skips); FrameTime input, KeyParity launch (captain/deckhand/officer/host/solo) and PrivateCard each exited 0. See `related.json`.

## Coordinator handoff — test-only patches, not applied to shared files

Each diff uses project-root `a/` and `b/` paths. All three passed `patch --dry-run --fuzz=0 --batch --forward -p1 < Evidence/OwnWatch/NAME.diff` at handoff, applied without fuzz to disposable copies, and all four target files passed `node --check`. Review against the current owner's changes before applying. `fixtures.json` identifies the exact diff hashes and smoke results.

1. **`finish-page.diff` → `Tests/FinishFix/{run,verify}.mjs`**. The JS-only snapshot let `Tests/FleetPerf/site.mjs` fall back to Stage-M's old HTML and CSS. With the current JS, that combination reproduced a null menu element and disabled Launch. Snapshot and verify HTML/CSS with the JS; retain the frozen manifest for other assets. Also refresh the test's audio-muting hook: the old pattern hit zero times, the new one exactly once per loader. Both patched loader variants opened the offline menu with zero page/route/socket errors. The stale negative control used the corrected audio hook to isolate the page mismatch. This was a menu smoke, not the full C#-backed render replay.
2. **`harbour-flow.diff` → `Tests/Harbour/party.mjs`**. Have each captain choose 3 or 12 *after* selecting rival and check the stepper is hidden for ordinary and numbered crew. Exercised the actual patched pre-submit helper in the two private browser variants, stopping before live launch. No harbour/server run.
3. **`private-card.diff` → `Tests/PrivateCard/check.mjs`**. Strengthen the checks for choosing hull and crew and the separate HOST.cmd capacity. The patched test passed against the current guide in a private copy: 14 screens, 4 manual links, A4 and Letter two pages each, no errors or external requests.

Other fixture notes: use matching HTML/CSS when `Playtest/qa/watch.mjs` or `bridge-deck.mjs --probe` overlays current JavaScript. Pinned stages are not proof of the current menu. `Tests/Bilge/flight.mjs` and `Playtest/qa/{damage,screen,founder,insurrection}.mjs` can set a count before Join; that still works but misses this bug. The dedicated OwnWatch test selects rival first. Keep historic BerthChoice defaults separate from today's initially blank, disabled numbered input. Do not modify old stage assets.

## Verified SHA-256

```text
5a3c1bcc0636a9e69fd8b695e35dd8357bfc8cac7f502d2d927cbc5985a616e5  Playtest/src/index.html
148f3c140abf5e3e8e1e7b9ba7124863d4bb3760f76103417ae8e2c6e178848d  Playtest/src/style.css
a1c0c056b25370843ec933db6fb4a0fd3e292ff9b85bca889012d17830f72b0c  Playtest/src/flight.js
ad6852265739a97986d6b2f0da746fdc47e6236c3a3edd9f3c7c59e926adfe51  OwnWatch in-memory Flight bundle
```

No transport, C#, gameplay, Editor, player saves, packaged build or common stage changes. No listeners, external services or live match. Integrate and test the matching page, stylesheet and bundle together in the coordinator's own build.
