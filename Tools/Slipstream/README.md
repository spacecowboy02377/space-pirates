# Slipstream verification

From the project root, `python -B Tools/Slipstream/verify.py` runs the managed and Flight checks. It builds only `Tests/Slipstream/Check.csproj` (local Unity managed modules and existing `Tests/UnityCompile` references), replays real session snapshots on hulls 02/05/10/24, and compares the two clients' geometry to the instrument wind. It needs no editor, host, saves, browser or game build.

`python -B Tools/Slipstream/verify.py --cpu-probe --existing` adds two independent checks:

- `--cpu-probe` uses local headless Chrome (`GAME_BROWSER` overrides its path), **requires SwiftShader**, blocks art requests and exercises the real Flight shader. A 128×32 crop at the original camera scale avoids losing a one-pixel tracer between sample rows. Open, aim, close-pass and partial-fade readings are in `Evidence/Slipstream/verification-cpu-existing.txt` for the combined run.
- `--existing` checks the saved `Tests/Slipstream/obj/base.png` against `Evidence/Slipstream/{helm.png,webgl.json,details.png}` with Pillow. It matches lit streaks to the current managed trace and checks that brightness leads downwind. The archived `webgl.json` records its original low-resolution probe, **not** the new CPU result. This mode does not replace captures. Do not clean `obj` before replaying them.

`--webgl` is a separate, opt-in **new** full-scene capture that loads art and replaces the image pair. It is not required for the CPU checks. Neither mode proves native HDRP rendering or stage wiring.

## Stage contract

- Flight: import `{Slipstream}` from `./slipstream.js`; create once with `new Slipstream(this.scene)` in `Ocean.prepare` **instead of** the old `guide` line cloud. Call `.draw(w,s,h,dt)` before `post.draw` on every frame, on all quality levels. Call `.reset()` on voyage reset and `.dispose()` only on final teardown.
- Unity: create `new Slipstream(kit)` once per `OrbitalStage`; call `.Draw(w,s,self,dt)` **after** `FrameCamera` with the active `MainCamera`. `.Reset()` clears a reused stage; `.Dispose()` precedes `kit.Dispose()`. StageKit owns the native resources.
- Pass the unmodified world, viewed ship, local hand and seconds. Both clients handle visibility, wind, and packet stalls internally; do not gate the call by room, or a stale batch can remain visible.
