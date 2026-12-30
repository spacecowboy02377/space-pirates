# Breakup — isolated casualty continuity replay (94 / 106)

**Current Flight (106)** — use the original managed sequence and the exact same art, without regenerating the baseline or writing to a stage:

```sh
python -B Tests/Breakup/run.py --current                # current source → Evidence/Aftermath/WebGL
python -B Tests/Breakup/run.py --current --audit        # verify stored bytes and drawings without a browser
python -B Tests/Breakup/run.py --current --audit --strict  # also require the independent Y-camera gate
python -B Tests/Aftermath/check.py                     # paired section, plate, lifecycle and cloth tests
python -B Tests/Aftermath/handoff.py                   # separate offline WebGL cull/re-entry check
python -B Tests/Aftermath/sheet.py                     # make comparison.png from the two captures
```

`check.py` tests the installed source and a private copy with the [stage handoff](../../Evidence/Aftermath/stage-handoff.diff). `handoff.py` runs that wiring with real Flight range culling; both accept wiring already present. Neither edits either stage. Run browser steps serially. The managed checks compile against the installed Unity API, then exercise `Craft`, `Wreckage` and the live repair tools against the NativeLifetime scene recorder without launching Unity.

`--current` snapshots `Playtest/src` into the evidence folder and bundles it **in memory** with the existing FleetPerf hooks. It makes inertia, retained cuts and first-frame tool alignment mandatory. The moving bow leaves the close-up at +1 s: measure every submitted pivot against the launch trajectory and require all seven on every observer sample. Cold observers cannot reconstruct removed holes or zeroed velocities. The cold replay subtracts only the live impact velocity × elapsed ticks from the warm vertices, and checks no invented tear or blast. [Results](../../Evidence/Aftermath/report.md).

## Archived development stage (94)

From `D:/space pirates`:

```sh
python -B Tests/Breakup/run.py --stage Stage-P
python -B Tests/Breakup/run.py --audit
python -B Tests/Breakup/run.py --audit --strict
python -B Tests/Breakup/sheet.py   # optional comparison sheet; installed Pillow + Windows Segoe UI
```

The first command replaces this test's own `Evidence/Breakup` capture using an existing development stage and installed SDK/Chrome. Use `--managed` instead to regenerate only the deterministic trace. `--audit` checks the saved captures against the assemblies, GLBs and original JS; `--strict` additionally runs the four proposed presentation gates, not simulation obligations. Stage-P is expected to fail those four. `GAME_BROWSER` may point to an installed Chrome executable. No package restore, server, game executable, multiplayer link, Unity session or saves.

Component commands: `python -B Tests/Breakup/run.py --stage Stage-P --managed`, `node Tests/Breakup/render.mjs`, `node Tests/Breakup/contacts.mjs`, `node Tests/Breakup/reentry.mjs`, `node --test Tests/Breakup/audit.test.mjs`. Run browser steps serially. `render.mjs --smoke` uses separate preview output; it is not complete evidence.

* `Trace.cs` compiles via the installed Roslyn compiler against a disposable copy of the staged DLL. The DLL is a library reference, never the entry point. Two runs must have identical uncompressed tapes. A new `GameSession` uses no `Ledger`; guest viewpoints are in-memory delegates. Only initial formation is placed. Normal commands fire a cannon into the fore curtain and two missiles through the hull. With repair watch on standby, a fourth shot disables the ship. A real patch order, boarder and nearby crew precede two endings: lethal storm lance vs unassisted drain to zero. A moving split, late expiry, ordinary rescue and another kill on the returned hull complete the tape. `tape.jsonl.gz` holds three views per tagged world frame.
* `render.mjs` uses only `Tests/FleetPerf/site.mjs`'s in-memory socket, rAF and Ocean access hooks on staged JS. Playwright fulfills requests from local files offline, with a fresh profile, mute and Lean 960×540 CPU SwiftShader. The witness seeds randomness during draws, sets the display clock at packet ticks, uses legal starting camera settings and sends wheel/Y input. Sampled time includes gaps outside the critical window; this is not a frame pacing test. The observer, victim and visitor are separate runs. The rescue button press and the managed relaunch dispatch are checked independently, not through a live bridge.
* `samples.json` contains main-pass mesh witnesses, world positions, visibility, camera and UI. `frames/` contains unannotated WebGL canvas exports without HUD. Controls ending in `-cut-control` toggle only the observed tear uniform at the same pose; the original is restored and checked. `platePixels` toggles only drawn wreckage. Differences count pixels with any RGB change ≥8/255. Draw submission does not prove unoccluded final pixels; controls and screen projections are separate.
* `contacts.mjs` uses the installed local Three.js GLB loader, fits the rendered rigid basis using primary-pass vertex positions and validates all seven section witnesses. It measures submitted scar/repair origins against nearest actual staged triangles, not physics bounds. Cloth distances use rest geometry; the point of interest is pinned around the cut. `reentry.mjs` separately starts cold at +5.1 seconds and follows the replacement into its next wreck. No comparison to a native Unity render is implied.
