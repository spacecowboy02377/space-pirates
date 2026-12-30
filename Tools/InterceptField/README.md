# 33 / Interception

## Stage wiring

Use **one field per client/stage**, never one per ship. Supply the currently viewed ship (`World.On(self)` / `this.s`, including boarding), not necessarily the player's home ship. Keep `Draw` running in hidden rooms: it consumes signals there without flashing them when the camera returns.

* In `OrbitalStage` construct `new InterceptField(kit)` once. For interpolation and exact stage culling, assign `field.Resolve = id => fleet.TryGetValue(id, out var craft) ? craft.root : null;` once in the constructor. Call `field.Draw(w,s,self,dt)` after craft posing and cleanup. `field.Reset()` clears state on teardown; `StageKit` owns the material, mesh and texture.
* In `Ocean` import `{InterceptField}` from `./intercept-field.js`. Instantiate `this.field = new InterceptField(this.scene)` once and set `this.field.fleet = this.fleet` once. Call `this.field.draw(w,s,h,dt)` after the fleet updates and before `this.post.draw`. `this.field.reset()` releases the GPU objects, detaches the mesh and clears the voyage cursor. The next visible effect recreates the batch. Both pose bindings are optional; unbound instances use snapshot poses.
* Remove `Craft.barrier` / `Vessel.shield` construction and updates. In `CombatArt.Effects` and `Debris.sync` change the old `cool` condition to match **seal only**; leave flare audio and the simulation alone. Otherwise both deployment and deflection still get the old generic spark shower.

## Contract

`Ship.protection` shows only close, quiet blue corners. `Ship.shield` drives six broken runs of teal links with brass ferrules, an opening front moving out from the hull and a short fade before expiry. Both timers may be nonzero after casting off. No deployment is inferred from charge count, rearm, a missing projectile, or a retained message. At weapon posts the local hull and its lattice are hidden, remote guards dim, and the hit uses two open caps rather than a full ring or a white centre flash.

`World.Ballistics` emits **`flare` / `Shot deflected`** with the projectile owner's ship ID, or zero. `Signal.at` fixes the contact in world space. A nearby live screen only orients it; the burst still works if that screen has already dropped. Each client keeps its own increasing signal ID, accepts contacts at most nine simulation ticks late, and expires them at half a second using both snapshot age and elapsed draw time. `Reset` is the voyage boundary, not a room transition. This uses the existing English signal text because there is no separate deflection opcode.

One depth-tested, transparent, unlit mesh streams only the used vertex range. Storage is bounded for the simulation's 12 hulls and 24 recent signals. Detail drops at 185 m and cuts out at 515 m, inside both Lean vessel limits. No models, simulation state, saves or scene assets are edited.

## Offline proof

From `D:/space pirates` with the installed SDK, cached Unity/HDRP references, existing Playtest dependencies, Chrome, NumPy and Pillow:

```bash
python -B Tools/InterceptField/verify.py --clip
```

Omit `--clip` if FFmpeg/ffprobe are not installed. `GAME_BROWSER` overrides Chrome. The test project reads the installed Unity 2022.3.57f1 CoreModule and previously compiled `Tests/UnityCompile/bin/Release/netstandard2.1` HDRP references; it does **not** build that shared project. Restore sources are local only. Outputs use `Tests/InterceptField/{bin,obj}` and `Evidence/InterceptField`.

`Check.cs` compiles the actual renderer for C# 9 / .NET Standard 2.1 and executes the managed geometry composer under .NET 8. Real dock, undock, watch, flare and battery orders are stepped and round-tripped through `Codec.Snapshot` / `Decode`. Node checks the interleaved position/UV stream and palette across clients, and replays 10 Hz packets at 60 Hz. The lifecycle tests cover duplicate and simultaneous signals, ring eviction, hidden rooms, loss, distance, reset and worst-case buffer reuse.

`render.mjs` bundles the real Shipyard, Vessel, Debris projectile view, Orrery, Optics and new field in memory. Playwright fulfils only local files. The isolated view suppresses legacy shield geometry and generic sparks, matching the wiring above. `pixels.py` compares paired framebuffers with identical camera, ship pose and tick, checking visible colour, area, directional expansion, sight centre, draw count and complete disappearance. The main sequence and silent clip use the Ghost trace. Other designs use the same defence state for visual fit checks.

Review `sequence.jpg`, `interception.mp4`, `detail.png`, `lookout.png`, `battery.png`, `verification.json`, `frames.json` and `pixels.json`. Captures are Flight Test WebGL, **not native Unity playback**. Unity shader import, exposure and GPU output require an editor/player run and are not part of this offline check.
