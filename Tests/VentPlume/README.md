# VentPlume • offline reproduction

[Results and limitations](../../Evidence/VentPlume/report.md) · [Paired patch](../../Evidence/VentPlume/VentPlume.patch)

Use Windows Git Bash from `D:/space pirates`. No service, Unity Editor/player, network, real browser profile, install or game save is required. The supplied evidence is already generated. Read-only checks (including the three original archives):

```sh
git apply --no-index --check Evidence/VentPlume/VentPlume.patch
python -B Tests/VentPlume/verify.py --clean
```

To **reproduce** the reports on the same machine, with scratch only in `Tests/VentPlume/.work` and publication only under `Evidence/VentPlume`:

```sh
python -B Tests/VentPlume/study.py prepare apply stock trial full checks render ranges compat plates
python -B Tests/VentPlume/verify.py
python -B Tests/VentPlume/study.py clean
python -B Tests/VentPlume/verify.py --clean
```

`prepare` starts from the existing 04.4 developer archive, verifies each C# file against the Unity archive and extracts just the staged Flight hull/surface art. `apply` only checks the live and stock paths; it writes solely to `.work/trial`. It then reverse-checks there and confirms only the two BreachFX files differ. The patch is a normal unified diff, paths relative to the game root. Don't run `record` during replay: that regenerates the patch from private source copies for authoring.

- Existing local prerequisites: Git, Python 3.11+ with Pillow (animated WebP) and NumPy, Segoe UI and Consolas, Node with `Playtest/node_modules` (Three, esbuild, playwright-core), Chrome, .NET SDK 8.0.408, Unity 2022.3.57f1 managed assemblies and `Tests/UnityCompile/bin/Release/netstandard2.1` reference DLLs. Build feeds are cleared. The drivers use local copies/references, temp directories and the browser pipe only. No network listener.
- `stock` / `trial` compile and run real simulation/session code and the existing BreachFX managed tests, then write a deterministic in-memory-game observation tape to scratch. `full` compiles both complete Unity source trees with the Unity defines and local DLLs. Neither runs a player. The JS parity checks use esbuild and the installed Three runtime without writing outside scratch.
- `render` uses offline Chrome via request fulfillment for the verified local assets, never a dev server. It requires WebGL2, floating point render targets and `EXT_disjoint_timer_query_webgl2`. All mandatory visuals are actual readbacks of the staged Ocean/Optics scene, not a software reconstruction. The measured intervals exclude capture and encoding. `compat` independently copies current project modules into private `currentBefore` / `currentAfter`, applies the same patch only to the latter, compiles both and checks the same camera, LOD and lifecycle cases against the staged art. This optional step is meaningful only while live simulation and BreachFX inputs still match 04.4. Run without `compat` to isolate a **fresh** release-only study before any integration changes.
- `ranges` repositions the same true keel hit at sixteen ship-centre distances, maintaining an orthogonal target basis. Its `work[]` order is **muted sheet, stock, duplicate stock, trial**; the two signal measurements compare to the otherwise identical scene with just BreachFX muted. No new hit is claimed. The render evidence is distinct from the Node geometry sweep.
- `plates` verifies every raw captured delta, exports lossless native-resolution crops, full scope examples, a lossless 20 fps comparison with matched phase and the build/tape/timing evidence. The animated sequence is 32 samples at 50 ms intervals; every third 60 Hz draw, starting at 0.37 s. Raw WebGL `samples[]` work arrays are ordered **stock, duplicate stock, range only, trial**. `changed[]` compares the last three against stock. `clear` counts pixels with maximum absolute RGB-channel difference ≥24. `projection.at` is the true wound centre. `range` in the projection is camera distance; `metres` is the ship-centre policy input. The synthetic tier fixture uses the real range fallback with a null eye; it is independent of the hull separation. `geometry.json` surface area sums both triangles of every submitted quad, not projected coverage.
- `data/results.json` records independent readback, raw RGB hashes, motion counts and timings. The timing pairs are `[stock, trial]` or `[stock, stock]` in A/A; submission and GPU values in ms per frame, compose in µs. Reported p50 and p95 are `numpy.percentile`. `paired` in the summary contains p5, p50, p95 of (second − first). `block=8` covers eight consecutive matched jitters per arm; samples are divided by eight. Work counts are per frame. Hardware, system load and GPU scheduling affect costs. Tiny subthreshold differences in the last colour bit can occur even between identical draws. No isolated-shader, cold-start, native HDRP or FPS claim.
- `clean` deletes only the named scratch tree, including extracted code/art, compiler outputs, private browser temp and unselected full-resolution PNGs. The retained evidence contains no executable binaries or art source copies. When integration is underway, do not rerun against a moving target without preserving the original evidence.
