# Damage-control playtest

Run from `D:/space pirates` with Node, the existing `Playtest/node_modules/playwright-core`, and Google Chrome (`GAME_BROWSER` can specify another local Chromium executable):

```sh
node Playtest/qa/damage.mjs          # all three, fresh match for each; nonzero on any failure
node Playtest/qa/damage.mjs damage   # port cannon, cabin seal, exterior repair
node Playtest/qa/damage.mjs oxygen   # separate full-tank EVA, HP loss, recovery below
node Playtest/qa/damage.mjs prompt   # regression: R must not be advertised on the sole assigned leak
```

The launcher uses `Evidence/Builds/Check-D/Builds/Playtest/SolarCutthroats.exe --no-browser --port 39186 --saves "D:/space pirates/Evidence/DamageControl/Saves"`. It waits for the child’s own startup banner and closes only that child at the end. If unavailable, the only fallback is an existing `http://127.0.0.1:39175` QA server; the console and JSON identify which player ran. No build is invoked.

Each case opens two isolated, headless, muted 960×600 Lean clients, in Free sail, three hands per ship. The Keelwing captain hosts; the Secondhand Ghost captain joins as a rival on loopback with an ephemeral private code and TCP port. Neither code nor voice is recorded. Only browser clicks, form entry and keyboard commands drive the game. No game objects, packets, save edits or virtual clocks are used.

`Evidence/DamageControl/<case>.json` contains checkpoint HUD text, timing assertions, errors and associated PNG names. `ms` is the monotonic time **within the named ship’s page**, not a shared clock. Durations use observations on one page only. A 65 ms polling interval, 10 Hz network snapshots and HUD refresh create sampling error; the 3/15/30-second tests allow ±0.6 s. Placement starts when the visible deployment countdown begins, excluding walk time; autonomous time starts at the meter change to “hands free”. The oxygen gauge rounds to tenths while the alert counts remaining whole seconds: both must reach zero in 30 s, within 0.25 s of each other, and damage cannot start while either is positive. Threshold crossings, station changes, gauge recovery and health stability are checked in addition to elapsed time.

`prompt` is an independent negative test for contradictory UI. On Check-D it fails with both messages in the capture. This failure does not bypass the full repair or oxygen cases. Do not interpret a nonzero combined run as a failed robot timer without checking the per-case reports.
