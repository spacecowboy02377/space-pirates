# Wreckage / structural break

Presentation only. The existing `Craft` / `Vessel` still owns the seven hull sections. `Effects` / `Debris` still produces the initial burst. The new layer adds neither audio nor another explosion. Leave the stock effects and the simulation unchanged.

## Wiring (for the integrating stage owner)

- `Unity/Assets/Scripts/Client/OrbitalStage.cs`: add `readonly Wreckage wreckage;` beside `fencing`; assign `wreckage = new Wreckage(kit);` in the constructor. In `Draw` insert `wreckage.Draw(w, s, self, dt);` after `Effects(w,s,dt);` and before `FrameCamera(...)`, outside the fleet loop. In `Dispose` call `wreckage.Reset();` before `kit.Dispose();`. StageKit owns the mesh, lookup and cloned material.
- `Playtest/src/stage.js`: `import {Wreckage} from './wreckage.js';`. In `Ocean.prepare`, add `this.wreckage = new Wreckage(this.scene);` after constructing `Debris`. In `Ocean.draw` insert `this.wreckage.draw(w,s,h,dt);` between `this.fx.draw(dt);` and `this.post.draw(...)`. In `Ocean.reset`, add `this.wreckage?.reset();` next to `this.fx?.reset();`. No `snapshot` hook. Reuse the pool between trips; call `this.wreckage.dispose();` only when discarding the scene permanently.
- Both: use the observed `s` (including boarding), not `home`. Do not reset on ordinary snapshots, respawn, camera or room changes. Reset starts a **new match**: IDs may repeat then. Pass frame delta in seconds, zero when intentionally paused. Always call the layer on indoor frames too, to consume hidden events and advance expiry.

A fresh `explosion` is matched to the actual `Mode.Split` ship by ID; a full 24-entry log can also be bridged by a witnessed live-to-split transition. Stale / repeated ticks cannot launch the same burst again. `Navigate` zeros lost-ship velocity one tick after the hit, so use the last live sample if a remote snapshot skipped the impact velocity. Opposite impulsive pairs start at the GLBs' `z = ±7 m` seams. The bow, radial up, velocity and spin stay in simulation space; only WebGL vertex X is reflected. Lighter fragments spin faster and burn out sooner. No scene lights, dynamic bodies, sound sources or gameplay changes.

One depth-tested, transparent mesh per stage uses the existing retained HDRP `SolarRendering/UnlitAlphaEmissive` and a matching linear lookup in Three.js. There are three banks of 20 pieces for the whole fleet. The viewing ship's burst is retained if more ships split simultaneously. No draw after 4.4 seconds, in the cabin or market, or beyond 510 m.

## Recovered evidence review

- `Evidence/Wreckage/production.jsonl`: one lance fired through `World.Act` with `op="special"`. Life support exhausts ship 3's air at tick 1 (`Suffocated`, alarm, no fragments). The shot splits ship 2 at tick 8 (`Split`, `wreck` already 29.96667); the shooter's `ore` and `impact` follow the explosion. Both implementations release only ship 2's 1,376 vertices. At tick 11, skipping the impact packet and rolling the explosion out of the 24-event log recovers the same geometry from the previous live sample. No birth on a first observation of that truncated log. Both are clear at tick 141.
- `24-lifecycle.jpg`, `24-pairs.jpg`, `fleet-review.jpg` and full-size `24-close.png` inspected from the existing WebGL captures. The hot rim follows the notched red plate rather than crossing the gap. Cool plates outlast the bright stock sparks. Disabled and air-loss frames keep an intact silhouette; the expired image is pixel-identical to stock. The existing renders use the direct `Hit` trace, not the separate mixed-loss trial above.
- Nine same-frame WebGL comparisons: one extra draw while active, zero on disable, suffocation or expiry. All seven original sections and stock spark counts agree within each pair. Only the three `24-break`, `24-close`, `24-clear` stock PNGs are retained; the other comparisons use recorded render counters. This is not a native Unity render or an integrated-stage test.

## Isolated verification from `D:/space pirates`

```text
dotnet build Tests/Wreckage -c Release --no-restore --disable-build-servers
dotnet Tests/Wreckage/bin/Release/net8.0/Wreckage.dll
node Tests/Wreckage/lifecycle.mjs
python -B Tools/Wreckage/verify.py
```

Use the local-only restore configured in `Wreckage.csproj` if `obj/project.assets.json` is absent. Reuse existing images and clip when replay inputs are unchanged. Only to refresh the renders, run `node Tests/Wreckage/render.mjs` and `node Tests/Wreckage/render.mjs --clip` before the Python verifier.

The test project only reads installed Unity 2022.3 managed modules and existing `Tests/UnityCompile/bin/Release/netstandard2.1` HDRP references. It does not build a shared project. The .NET Standard 2.1 target checks API compatibility; .NET 8 runs the pure managed batch with `World.Act`, `Step`, `Hit`, life support and relaunch. `Tests/Wreckage/obj/geometry.bin` is an intermediate used by the Node parity test. Regenerate it with the first two commands after a clean. The benchmark measures warmed CPU geometry composition, not GPU frame rate.

Rendering uses installed Playtest dependencies, local Chrome (`GAME_BROWSER` override), in-memory esbuild and Playwright route fulfilment. There is no host, live network, editor, microphone or save path. The atlas and position tests exercise managed math, not Unity graphics. FFmpeg/ffprobe and Pillow validate the silent WebGL clip, same-frame image pairs and post-expiry pixel equality. Stock sparks use existing randomisation; each pair shares one real particle state. Outputs are under `Evidence/Wreckage/`: `24-split.mp4`, `24-lifecycle.jpg`, real framebuffer PNGs and `managed.json`, `lifecycle.json`, `webgl.json`, `verification.json` with the measured results.
