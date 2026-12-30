# Riven Hull / private handoff

[Findings, stills and budgets](../../Evidence/RivenHull/README.md) · [Paired candidate](riven.patch) · [Applied copy](../../Evidence/RivenHull/final/trial/)

Nothing is installed. The two modules and two hooks travel together. The patch adds `Playtest/src/riven.js` and `Unity/Assets/Scripts/Client/Riven.cs`, and hooks `Vessel` in `Playtest/src/ships.js` and `OrbitalStage.Craft` in `Unity/Assets/Scripts/Client/CombatArt.cs`. No manifest, simulation, resource, asset, build or shader changes. No edit to Wreckage's event clock. Keep the normal Editor-prepared `SolarRendering/UnlitEmissive` variant that `Manometer` already uses. As for the other C# sources, let the normal Unity import create metadata when integrated; no Unity invocation is part of this study.

## Review or apply in a disposable integration checkout only

From a project root containing the untouched target files, with Git for Windows:

```bash
git apply --check --whitespace=error Tests/RivenHull/riven.patch
# Only in the intended private integration checkout, after review:
git apply --whitespace=error Tests/RivenHull/riven.patch
```

To back out there, first `git apply --check -R Tests/RivenHull/riven.patch`, then `git apply -R Tests/RivenHull/riven.patch`. Don't apply over later edits to the same hooks without reviewing them. Isolated source-list harnesses which extract just `Craft` will need the new type (or an inert `Riven(Transform[],int)`/`Dispose()` double for sail-only probes). Include `riven.js` in any hand-picked Flight source copy. The standard application uses a relative import and the normal Client compile glob. These are not changes to either test suite.

## Repeat without touching the shared clients or art

Start with the **unpatched** project. Use the existing Playtest npm dependencies, .NET 8 SDK/reference packs, installed offline API references used by `Tests/NativeLifetime`, Python with Pillow/NumPy, and a local Chrome. No server, Unity, game session, network fetch, art regeneration, timings or package installation. Pick an unused lower-case evidence label; `stage` will refuse to overwrite it. Example for Git Bash:

```bash
cd 'D:/space pirates'
python -B Tests/RivenHull/check.py inspection-01
# Optional: prove both bundles resolve without launching Chrome.
node --no-warnings Tests/RivenHull/render.mjs inspection-01 --bundle-only
# If visuals are needed, run this ONCE; all pairs share the one disposable browser.
node --no-warnings Tests/RivenHull/render.mjs inspection-01
python -B Tests/RivenHull/measure.py inspection-01
python -B Tests/RivenHull/plates.py inspection-01
python -B Tests/RivenHull/base.py verify inspection-01
```

Set `GAME_BROWSER` to a native Windows Chrome executable if necessary; point TEMP/TMP/TMPDIR at the session scratch folder. The browser has a single offline context; only locally fulfilled requests to `riven.invalid` are accepted. Never run a second one to repeat the recorded study. Re-measuring **existing** evidence requires no browser: `python -B Tests/RivenHull/measure.py shape final` and `python -B Tests/RivenHull/plates.py shape`. The original browser used `--interactive` so each version could be inspected before continuing in that same process. `render.mjs` automates the final shot list for a new label.

- `base.py` freezes both seam files, records input hashes, extracts four historical hits, then uses `git apply` **only** in the new private trial. Its root invocation is `--check` only. `check.py` requires the unmodified cases to fail specifically for flush plates before testing the trial. `overlay.mjs` swaps only the two private JS sources at their real module URLs. Other source and art are read-only.
- `contract.mjs` uses the actual GLTFLoader and Flight code; Node stubs image decode only. The four real-contact rays exclude the cosmetic scar and test mesh/material references and versions. Split samples include all meshes under the target section, not just the attachment. `register.mjs` compares every emitted managed vertex, UV and wound triangle after reflection; it also checks physical intersections, actual panel bounds and disposal. The strip parser is specific to this prototype. If the tessellation changes, review its grouping rather than relaxing the fit checks.
- `managed.py` copies the current C# source set into a temporary subdirectory of the private run, compiles against the installed API references with warnings as errors, then builds the existing handle recorder with two probe entry points. `Probe.cs` uses the real orders, loss, SCF2 reader, `Craft.Draw` and disposal. `skin-N.bin` contains three `Bow/Hull/Stern` records: little-endian signed int vertex and index counts, `float32 xyzuv` per vertex then `int32` indices; `trial-frame.json` is a base64 transport of those same bytes. Baseline has no inserts. No Unity renderer is emulated.
- `studio.js` renders real HDR Flight frames. For the managed study only, it uses the recorded C# XYZ/UV/index buffers and the seven managed local transforms in Flight's camera, on Flight donor shells and shading. `silhouette.py` requires exact equality in 108 additional binary projection pairs. `measure.py` validates the cross-run source equivalence, controls, poses and draw budgets before counting changed pixels. `plates.py` only crops, scales contact sheets and captions in the margins. Windows Segoe UI and Consolas are used for labels.

Integration acceptance still requires the project's normal native HDRP visual review when allowed. Check all four ends in both sun and shadow, including reset and near/far changes; the managed API and replay do not certify native colour, actual GPU allocations, or frame time.
