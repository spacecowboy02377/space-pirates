# BreachFX — damage control

## Wiring

The new modules are independent of stage ownership. No simulation, asset, save or networking changes are needed. One instance per stage. Bind the stage's existing wound map once so the batch follows interpolated hulls and cloth anchors instead of the last packet. Bindings survive reset; rebind only if replacing a map or cabin object.

**Unity**, `Solar.OrbitalStage` (same assembly as internal `StageKit`):

```csharp
readonly BreachFX breach;
// In the constructor, with the existing kit and wounds dictionary:
breach = new BreachFX(kit);
breach.Bind(wounds);
// Once per Draw, after Impacts(w,s,indoors,port) updates those transforms:
breach.Draw(w, s, self, dt);
// In Dispose before kit.Dispose():
breach.Reset();
```

`StageKit` retains the runtime mesh, linear RGBA atlas and material for disposal. The existing `RenderAssets` build step supplies `SolarRendering/UnlitAlphaEmissive` (the same template used by IonWake). No new resource or shader variant is added.

**Flight**, `Playtest/src/stage.js`:

```js
import {BreachFX} from './breach-fx.js';
// In Ocean.prepare after this.fx and this.cabin have both been created:
this.breach = new BreachFX(this.scene);
this.breach.bind(this.fx.scars, this.cabin);
// Once per Ocean.draw between this.fx.draw(dt) and this.post.draw(...):
this.breach.draw(w, s, h, dt);
// In Ocean.reset:
this.breach?.reset();
```

`reset()` removes and disposes the WebGL batch; the next visible site creates a fresh one. Without the optional binding either implementation can still run directly from snapshots. Pass the current occupied vessel `s`, not always the player's home. The JS basis reflects simulation X once; ship meshes and cabin coordinates are not reflected a second time.

## What each state means

- Open skin: crossed frost sheets, mist, ice slivers and tumbling alloy flakes flow outboard, or toward the rupture in the cabin. Reach follows `ship.pressure`, not reserve `air`. Very low pressure exposes warning marks; at vacuum no gas or flakes flow.
- Worker deployment and robot welding: `worker`/`install` and `done` drive guides, a 19-cell advancing weld and sparks. The jet does not stop early. Existing CombatArt/Debris retain the robot, scan bar, scorch, ring and impact bursts. SailDamage owns tears. Non-skin repairs get traces, not frost or a new scar.
- Interior closure: a matched `seal` event and previously observed deadline trigger one local locking sweep. The temporary hex plate displays eight live pressure bars. Its bottom edge tilts up toward the walk camera; side plates stay clear of the bottle racks. A dark split with amber stitches remains outside until structural repair removes the wound.
- One depth-tested transparent batch, up to 12 sites with capacity for 96 quads each. Local hazards/tools precede local seals and nearby active targets (220 m). No new emitter, object or list per particle or frame. Market, docked, lost, hidden local gun/lookout and inappropriate cutaway sites are excluded.

## Reproduce from the project root

Use the existing .NET 8-compatible SDK/runtime, managed Unity 2022.3.57f1 modules and local HDRP references in `Tests/UnityCompile/bin/Release/netstandard2.1`, plus the existing Playtest Node dependencies, Chrome, Python with Pillow/NumPy and FFmpeg. Override `Managed` for another managed assembly directory or `GAME_BROWSER` for another Chromium executable. No Unity, game server, package installation or build-tree writes are involved.

```sh
node Tests/BreachFX/flight.mjs
dotnet build Tools/BreachFX/Api.csproj -c Release
dotnet run --project Tests/BreachFX -c Release -- Tests/BreachFX/obj/study
node Tests/BreachFX/render.mjs
node Tests/BreachFX/render.mjs --stage
python -B Tests/BreachFX/pixels.py --stage
python -B Tools/BreachFX/boards.py
node Tests/BreachFX/render.mjs --clip
```

The study fires a swept projectile using the production `World.Step`, then uses real room changes, patch orders, depressurisation and both repairs. It writes disposable snapshots, C# vertices and atlas bytes to `Tests/BreachFX/obj/study`. The Node renderer bundles in memory, intercepts only local art requests and runs in a private browser profile. The standalone stage smoke attaches only to the private `Ocean` instance if the parent hooks are absent. `stage.json` records which path ran and confirms teardown.

## Evidence and limits

See `Evidence/BreachFX/Comparison.jpg`, `Damage-control.jpg`, `BreachFX.mp4`, `stage-*.jpg` and the accompanying JSON. `*-before.png` includes the existing damage renderer. `*-flight.png` adds the JS module; `*-managed.png` replays the actual C# geometry, UVs and procedural atlas via WebGL on the same scene. These are **not native Unity or HDRP screenshots**. The comparison accounts for the existing per-client cabin offset in this broadside fixture. The allocation check covers the warmed C# geometry loop, not native uploads or a Unity player profile. The silent clip uses actual WebGL frames with cuts between stages; the pressure recovery interval is accelerated and labeled.
