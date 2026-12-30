# Lean scene audit — Stage-L, offline

[Measurements and limitations](../../Evidence/LeanScene/report.md) · [Proposed patch only](pivots.patch). Nothing here applies a change to the checkout, republishes the game or runs a server. From `D:/space pirates` using Git Bash, first verify the recorded run without a browser:

```sh
node Tests/LeanScene/verify.mjs
node --test Tests/LeanScene/contract.test.mjs
node Tests/LeanScene/check-proposal.mjs
```

`LEAN_BASE=1 node --test Tests/LeanScene/contract.test.mjs` is the negative control. The stock mesh traversal must fail the new zero-extra-mesh-compositions test, not the pose/repair test. `check-proposal.mjs` dry-runs Git against the checkout; it applies the patch **only** to a disposable copy inside `Evidence/LeanScene` and checks the resulting source digest. If other work has landed, the dry run can fail by design. No shipped tests are edited.

## Optional retake, one browser at a time

Use a new label for each run; existing evidence is not overwritten. The angle variable chooses a hardware ANGLE backend, not an emulated GPU. Use Vulkan for the strict pixel test on this machine: the default and OpenGL backends failed an unchanged-frame redraw control. No visual tolerances or discarded samples. The D3D11 measurements are kept separately. Avoid concurrent runs.

```sh
node Tests/LeanScene/survey.mjs retakeSurvey
node Tests/LeanScene/surfaces.mjs retakeSurfaces
node Tests/LeanScene/graphics.mjs retakeMenu
node Tests/LeanScene/pilot.mjs retakeDiagnostic
node Tests/LeanScene/precision.mjs retakePrecision
node Tests/LeanScene/replicate.mjs retakeD3D
LEAN_ANGLE=vulkan node Tests/LeanScene/precision.mjs retakePrecisionVK
LEAN_ANGLE=vulkan node Tests/LeanScene/graphics.mjs retakeMenuVK
LEAN_ANGLE=vulkan node Tests/LeanScene/pilot.mjs retakeDiagnosticVK
LEAN_ANGLE=vulkan node Tests/LeanScene/compare.mjs retakePairVK
node Tests/LeanScene/verify.mjs retakePairVK
```

`verify` checks the delivered diagnostic folders plus the chosen pair folder. The optional OpenGL redraw probe uses `LEAN_ANGLE=gl`. Timings can vary; the CPU acceptance checks are intentionally strict. `compare` requires exact equality of every captured PNG, pose, panel, visible section, depth and draw-count record, plus >30% fewer compositions and positive median CPU savings in *both* orders with ≥18/24 pair wins in both workloads. An incomplete or failed browser run does not receive `status.json`.

## Inputs and isolation

- Reuses the project's existing Node, Three.js, Playwright Core, esbuild, Git, Chrome (`GAME_BROWSER` may override), .NET SDK 8.0.408 and 8.0.15 reference pack. No package restore. The .NET harness invokes Roslyn directly in a disposable private directory and calls `GameSession` and `Instruments` from the pinned Stage-L DLL, not the game executable's entry point. `Positions.cs` validates real boarding, weapons, cabin, market, stations and return actions. Fleet cases use the frozen `I-match-fleet/replay.tsv.gz` .NET packet tape.
- `inputs.mjs` verifies the manifest, all Stage-L Flight files, DLL and tape. It checks the separate published `Builds/Playtest/Flight/flight.js` for the settings branches; that is **not** the JS measured. The HTML, game scripts and resources measured are from `Evidence/Builds/Stage-L`. `Tests/FleetPerf/site.mjs` intercepts all asset requests, the Flight socket and animation loop. Browser context is offline, audio start disabled, Web Audio blocked, input disabled, no sound samples loaded. Validation reuses `Tests/FleetPerf/metrics.mjs` unchanged.
- `candidate.mjs` identifies only the `Damage` class. During the initial comparison, unmodified in-memory esbuild output matched Stage-L byte-for-byte and the second build differed only inside that class. Other source edits then landed. To reproduce without mixing builds, the browser harness now constructs the **same pinned candidate bytes and paired probe** from Stage-L and checks the original full hashes. The Node-only tests use a byte-identical snapshot of the original `ships.js` in `Evidence/FarTearsFinal/landed/source/Playtest/src` and actual staged GLB geometry. They stub only texture loading for transform tests, not the browser renders. The proposal does not include the concurrent changes.
- `survey` uses separate untimed draw/depth queries, full-color readbacks and matrix counts; `surfaces` queries actual WebGL attachment sizes; `graphics` checks menu costs and a diagnostic sphere substitution; `pilot` temporarily omits layers to measure cost ceilings, not alternative shipping settings. `precision` compares independent unchanged renders and unchanged reads. `compare` replays the two real constructors for fidelity and switches only the update function for paired timing. `replicate` interleaves A/A controls and A/B timing. No timer samples include the image capture or instrumentation pass.
