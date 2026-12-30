# Walk-up signals

The station art is ship-local, opaque, depth-tested geometry. Nothing is added to the HUD, camera, simulation, saves, or locked models. A seven-segment number and a broadside gun identify each battery; the muzzle and red/green arrow point outboard. A watch eye and one to four pips repeat the pedestal ID. A single arrow through two rails distinguishes climbing from descending. Teal corners only enclose the currently usable control. In particular, the stern and windscreen use the *walk-up pedestals*, not the distant lookout camera positions.

## Integration points (parent-owned files)

- `Unity/Assets/Scripts/Client/OrbitalStage.cs`: declare `readonly Stations stations;`. In the constructor, after both `cabin=kit.Fittings();weather=kit.Fittings(true);`, set `stations=new Stations(kit,cabin,weather);`. In `Draw`, before `FrameCamera(...)`, call `stations.Draw(w,s,self);` once, using the occupied vessel `s`, not always `home`. In `Dispose`, call `stations.Dispose();` before `kit.Dispose();`. StageKit already owns the two child objects, two meshes, shared material and palette. `stations.Reset();` is available if reusing the stage.
- `Playtest/src/stage.js`: add `import {Stations} from './stations.js';`. In `Ocean.prepare`, after creating the cabin and weather groups, set `this.stations=new Stations(this.cabin,this.weather);`. In `snapshot(packet,home,h)`, immediately after `const s=this.s=w.ships.find(x=>x.id===h.aboard)||home;`, call `this.stations.draw(w,s,h,packet.ui);`. The existing roots interpolate both batches; no per-frame draw hook is needed. In `reset()` call `this.stations?.reset();`. Call `this.stations?.dispose();` only if permanently destroying the Ocean instance, not when resetting a voyage.

`World.Nearby` chooses the action in Unity. Flight consumes its resolved `packet.ui.useLabel`, the current bridge's only E-action identifier. Changing those strings requires updating the small lookup table; the tests use actual `Instruments.View()` output and fail on drift. Neither client guesses the closest station, changes the reach radius, or tries to activate a control. Human-held posts are omitted, bots can be relieved, a boarder sees only the companionway, and active repair prompts take precedence.

## Offline check

From `D:/space pirates`, run either:

```text
node Tests/StationArt/check.mjs
node Tools/StationArt/render.mjs
```

The second includes the first. They use the existing .NET 8 SDK, installed Unity managed references and the cached `Tests/UnityCompile/bin/Release/netstandard2.1/Unity.RenderPipelines.*.dll` read-only. Only the local `Check.csproj` builds, with local-only restore and build servers disabled. Rendering uses existing Playtest Three.js, esbuild and playwright-core, plus local Chrome (`GAME_BROWSER` overrides its executable) with WebGL2 and float attachments. The bundle stays in memory, the tab is offline and any page request fails the check. No server, editor, shared build, asset import, save file or package installation is needed.

- `Check.cs` drives synthetic sessions through the real simulation and `Instruments.Press("use")`. It verifies all 14 actions, return locations, walking onto the submitted plaque centers, competing controls, repair and occupancy states. `Recording.cs` captures C# draw submissions at the Unity API boundary in .NET 8; a separate netstandard2.1 compile checks real StageKit and HDRP API signatures. The steady-state allocation check covers managed C# in the recording harness, not the engine.
- `geometry.mjs` compares the clients' palettes, positions, UVs, index streams and winding, checks a single X reflection in Flight, bounds the emitted focus around the actual `Nearby.at`, and tests idle index caching, reset and resource release.
- `Tools/StationArt/scene.mjs` uses actual `Compartment` / `Shipyard.interior` fittings in a rolled scene, synthetic deck timbers, crew and wheel. Flight calls the production `Ocean.observe` camera. **Unity-data is WebGL replay of the C# mesh submissions with the mirrored walk-camera projection, not a native Unity/HDRP render.** If `OrbitalStage.FrameCamera` changes, update `view()` accordingly. The two `Flight-optics-*` images also exercise production temporal rendering on a moving test deck.
- `Evidence/StationArt/Station-pair.png` contains unscaled crops: Flight above, Unity-data below. Left to right: starboard 3, stern, starboard watch, climb and descend. The other PNGs are full 960×540 frames. `metrics.json` measures 14 focused and two approaching views per projection. Pixel checks compare held-camera captures with no art, idle art and active art, reject focus changes outside the selected pad and check opaque blockers. `hidden` measures the repair case. `flightMotion` counts additional station motion proxies on cut, stationary, moving, held and reset frames. `memory` compares both resident marker sets against the warmed scene before and after disposal; it is not the whole game's memory footprint.
