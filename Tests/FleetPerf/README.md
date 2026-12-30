# FleetPerf — offline Flight Test combat regression

Use the project root (`D:/space pirates`). Requires the already-installed Playtest `esbuild`, `playwright-core`, Three.js and local Chromium (`GAME_BROWSER` overrides Chrome). New references also need a .NET SDK with the .NET 8 targeting pack/runtime. Nothing is installed, published, hosted, downloaded or saved to a captain profile. One run uses one headless browser, one context, one page and one WebGL renderer across all cases. Run serially.

## Run against the recorded reference

`Evidence/FleetPerf/reference/report.md` is the verified **before**, not an LOD result. The JS inputs were frozen at startup under `Evidence/FleetPerf/reference-src`; the complete compiled JS actually used, packet tape, hashes, raw data and screenshots are in the run directory. To compare the parent's build, substitute its actual stage root here:

```sh
node Tests/FleetPerf/run.mjs --stage=Evidence/Builds/Stage-LOD --baseline=Evidence/FleetPerf/reference --name=lod-stage
```

`--stage` accepts the stage directory **or** its `Flight` subdirectory. With no `--source`, this reads that stage's real `flight.js` and resources, not the current Playtest source. Only the in-memory QA transport, rAF registration and access to the Ocean instance are instrumented; a changed startup signature fails closed. No shipped file is patched. This is a renderer test, not uninstrumented distribution QA.

To test freshly edited JS with a staged asset set:

```sh
node Tests/FleetPerf/run.mjs --source=Playtest/src --stage=Evidence/Builds/Stage-LOD --baseline=Evidence/FleetPerf/reference --name=lod-src
```

`--source` is the directory containing `flight.js`, not the project root. The probe bundles it once at startup using Playtest's Chrome 110/minified ES-module settings. The stage defaults to `Builds/Playtest`; source mode can also use a frozen JS-only directory (static HTML/CSS then come from the stage). If only the four distant GLBs are missing from the asset set, pass `--lod-path='hull/far/{id}.glb'` **only in source mode**, replacing the example with the actual relative URL pattern requested by the loader. This explicitly maps `02`, `05`, `10`, `24` to `Art/ShipLOD/Web/{id}.glb`. No automatic fallback, source edits, or alternate model selection. For package verification use a complete stage and omit the alias.

Add `--check` to validate option parsing, bundle and probe anchors without creating a run or opening Chromium. Capture names are exclusive; omit `--name` for a timestamp. All inputs are project-relative or absolute under this game. Outputs go under `Evidence/FleetPerf/<name>/`. The comparison reuses `replay.tsv.gz` byte-for-byte, so later simulation edits do not bias one side or require another .NET build. The report includes signed absolute and percentage differences, warnings, and threshold alerts. Retain the full directory, not just `result.json`.

## Fresh pair or repeatability check

```sh
node Tests/FleetPerf/run.mjs --source=Evidence/FleetPerf/reference-src --stage=Builds/Playtest --expect=full --name=before2
node Tests/FleetPerf/run.mjs --stage=Evidence/Builds/Stage-LOD --baseline=Evidence/FleetPerf/before2 --name=after2
```

For an A/A control use the same input on both sides and `--expect=full` on the second run. The first command can instead use `--stage=<old-stage>` alone to obtain an old staged reference. Without either flag, `Playtest/src` is bundled. Compare builds on the same GPU, driver, Chrome version and idle machine. Repeating the same build can itself move timer tails; review per-window spread before attributing a change to LOD. Do not substitute an A/A result for an actual second build.

- Default plan: `--size=1280x720 --levels=Lean,High --frames=120 --rounds=2 --cycles=5`. Size must be 16:9, 800×450 through 1280×720, DPR 1. Optional `Cinema` uses the game's larger internal shadow map, not a larger viewport. Frames must be even, 60–160; rounds 1–5, cycles 3–12. Increase rounds for longer samples rather than extending the battle until ships sink. The candidate inherits the reference plan and cannot silently change it.
- `--expect=full` requires all visible ships to be full detail. `--expect=lod` (default with `--baseline`) requires full detail within `--near=160` m of the **camera** and LOD beyond `--far=350` m. Between those distances either is valid to allow hysteresis, but every model is counted. Tune the bands to the intended policy *before* comparing. `--expect=auto` (default without a baseline) still checks field size, quality, near detail, section completeness and mesh budgets, but does not require a distant switch. It is not proof of an LOD rollout.
- Exit 0: complete, no alerts. Exit 2: capture warning or cost threshold exceeded, evidence retained. Exit 1: runtime, invalid input or compatibility failure. `--help` lists options. Invalid captures must not be treated as improvements. The script rejects mismatched replay, plan, browser, GPU, full-mesh budgets and probe, and refuses a reference with errors or warnings.

## What the workload measures

- `Replay.cs` links the same Simulation and Session source as the offline .NET host. `GameSession.Begin` plus `World.Launch` fill twelve ships (three copies of each design, 144 people). Only formation/initial throttle and lifecycle fatal impulses are fixtures. Normal `World.Act` room, fire and special orders, `GameSession.Tick`, ballistics, damage, repairs, `Instruments.View()` and `Codec.Print` generate the packets. No socket, game host, game saves or Unity editor are needed. `dotnet` build/restore uses no package feeds and only disposable run-local artifacts.
- A fixed broadside view (azimuth 90°, elevation 10°, zoom 102 m, 51° vertical FOV) shows a real field, not twelve ships assigned to off-camera positions. **Packed:** 12 visible, including the flagship, flankers and distant hulls. **Range:** 12 active in the world; 8 within Lean's 640 m, two more within High/Cinema's 1,000 m, two beyond both. Culling is relative to the flagship, not the camera. The rendered UI and framebuffers are both captured.
- Fresh voyages reuse the same renderer. Each window consumes real .NET ticks, one snapshot per two actual rAF callbacks so the builds see the same game states even if one stalls. This is a fixed-work renderer replay, **not** realtime network, host throughput, Unity, or a claim that an FPS counter measures GPU time. The production `flight.js` callback still handles the HUD, muted audio processing, controls, snapshots, interpolation, effects and all passes. No simulated wall clock or `gl.finish` in timing. Playwright fulfills local files at a reserved invalid origin with browser networking offline; no public or loopback listener.
- 40 warm-up draws per window; an untimed visibility audit and GC checkpoint precede the last 12 warm-up draws. Every measured wall interval includes the following callback boundary, including the last. `frameMs` = callback-start spacing (`performance.now`), `rafMs` = browser timestamp spacing, `submitMs` = synchronous packet decode + game callback, not GPU completion. `drawMs` includes HUD work. Nearest-rank p50/p95/p99, mean, worst, stalls and elapsed-time FPS include hitches. Optional asynchronous `EXT_disjoint_timer_query_webgl2` samples every eighth draw; disjoint/unavailable results are never substituted with JS time. Near a display cap, compare GPU time, submit time and work counts rather than FPS alone.
- Counts come from Three's `renderer.info` after the whole draw, including shadows, velocity and post. Per-hull audits temporarily observe actual main-camera `renderBufferDirect` calls outside timing. They require the projected centre inside the view, seven geometry sections, and depth-passing `ANY_SAMPLES_PASSED` witnesses on the pre/post battle frames. The full model must submit 95–105% of its staged GLB triangles, the distant model 4.5–11.5%; this leaves room for plumes but catches both meshes being drawn together. These are draw-time witnesses, not exact final visible pixel counts. Use the unannotated PNGs to check overlap. The transition/respawn audits verify submission and identity without adding occlusion queries. No LOD label or HUD counter alone establishes visibility.
- Lifecycle snapshots exercise `World.Hit` → actual split → rescue delay → `World.Act("relaunch")` with fresh IDs → reposition into the visible formation, then leave + `Ocean.reset`. Repeated cycles record removed roots, empty maps, active/released renderer resources and CDP `Runtime.getHeapUsage` after forced GC **outside timing**, plus DOM counters. The empty checkpoint retains shared caches and the replay. JS heap, backing stores, sampled active `performance.memory` and Three's geometry/texture/program counts are separate data; none measures process RSS or VRAM. Flat counts over five loops are not proof of no possible leak.
- `metrics.mjs` specifies alert budgets. Examples: p95 wall above both +15% and +2 ms; median triangles above both +10% and +5,000; post-GC heap above both +15% and +6 MiB. Across repeated teardown cycles, first-to-last empty growth over 4 MiB JS, 2 MiB backing, any geometries/textures or one program triggers review. A deliberate cache can cost memory without leaking. Smaller deltas remain in `result.json` and the report.

## Verification

```sh
node --test Tests/FleetPerf/metrics.test.mjs Tests/FleetPerf/fleet.test.mjs Tests/FleetPerf/site.test.mjs
node --test Tests/FleetPerf/evidence.test.mjs
FLEET_PERF_RUN=lod-stage node --test Tests/FleetPerf/evidence.test.mjs
```

The first group validates simulation, culling, classification, comparator and actual staged/source probe compatibility without Chromium. The evidence test defaults to the local `reference` folder, rechecks the captured tape/bundle hashes, frame samples, PNG sizes, identity teardown and quality audits, and exercises the comparison with the actual repeat windows. Set `FLEET_PERF_RUN` to any captured directory name. It does not open another browser. `result.json` stores exact measurements, detailed per-hull audit rows, resources, limits and browser capabilities. Each `<quality>-<case>.json` holds the raw frames; `report.md` links those and the unmodified canvas PNGs. `*-hud.png` is the corresponding compositor view.
