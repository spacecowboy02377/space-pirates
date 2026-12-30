# Sparse impact replay

From the game root, using the installed .NET SDK and .NET 8 reference pack, cached Wreckage UnityEngine.CoreModule, Python 3.10+, Node, and Playtest dependencies:

```sh
python -B Tests/ImpactFix/run.py
node Tests/ImpactFix/render.mjs  # optional: installed Chrome, or GAME_BROWSER
```

All writes are isolated under `Evidence/ImpactFix`. No restore, native editor, saved games or HTTP listener. `live/` holds the source hashes, detailed report and compressed tapes. Unlike ImpactRead's historical A/B run, this uses **current** host and renderer sources, with no production patch applied. Temporary test-only changes to the historical relay fixture use two loaded posts, then swap occupants in flight: a new gunner cannot fire a still-reloading barrel. The audit requires distinct world contacts in the same packet and original gunner credit.

The in-memory GameSession delivers sparse packets twice at 3/6/9/15-tick intervals. The audit observes real spent bolts (including misses), damage, cues, HUD, launch cards, intercepts, a very short flight and log rollover. Managed rendering uses ImpactRead's CPU sinks, not Unity pixels. A second pass checks the same live particle pools through gunner → defender → gunner at zero delta, a one-second stall and a late join. A separate trace uses unpaired `World.Hit` calls, then drains a full reserve and relaunches each of the four hulls. `report.loss` rows are `[design, phase, tick, bursts]`.

The optional WebGL pass serves only local game assets via intercepted routes, with the ordinary Lean camera and no HUD. `live/webgl/result.json` records `[spark instances, Salvos vertices, field contacts]`. The spark pixel count compares the same frozen frame with only the generic spark layer off/on; it is not a fixed pixel golden. `wide.png` is the real miss view. `wide-control-no-berth-gate.png` omits only the nearby barred docking gate to isolate an unrelated obstruction.

## Adjacent gates

```sh
python -B Evidence/ImpactFix/adjacent.py --compat Salvos InterceptField BreachFX Wreckage ShipLog
python -B Evidence/ImpactFix/lod.py --compat
```

`--compat` applies `Evidence/ImpactFix/compat.patch` **only to throwaway test fixtures**. Omit it after the fixture owners update their suites. The stress generator now has a physical-post clock to clear alongside its other artificial resets. The FarTears CPU stub needs the shared mesh cache API; the new radial trim changes only five previously over-radius trajectory keys. `lod-live/input-deltas.json` records those differences. Neither workaround alters game code or bypasses any placement or handoff checks. `sails-live/` contains the independent 57-shot SailTarget check. The unrelated Session-only AlarmWatch priority proposal remains at its documented baseline (same 37 failed checks, including stale volley on wreck); it does not compile either renderer.

`failing/` and `private/` preserve the original renderer A/B with the same privately staged Guns proposal. The mechanics/cue digest matches between those two runs; the historical duplicate-contact and extra-launch failures are intentional evidence. `live/` is the current integrated result, not that historical scenario.
