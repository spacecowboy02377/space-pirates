# Harbor • PoseRig integration

Already connected through the two existing Fencing callers. **No asset export, prefab, editor setup, stage edit or new dependency is needed.** Include `Playtest/src/PoseRig.js` with `Playtest/src/fencing.js`. The native `Solar.PoseRig` is self-contained at the end of `Unity/Assets/Scripts/Client/Fencing.cs` so the standalone Fencing compilation still works without Harbor.cs or Livery.cs. This replaces the rigid-only description in `Tools/Fencing/README.md` for the three playable models.

## Stage contract

- Keep a single Fencing per stage. Use ordinary Shipyard GLB clones or `Harbor.Create("Crew" | "Officer" | "Captain")`. Keep the authoring axes (+Y up, +Z forward), and leave the original model/group names and local mesh transforms intact. Replace the actor on a rank change, as both existing callers do. Keep `fitLivery`/`Livery.Fit` on the actor, not on a mesh inside it.
- Call `fencing.draw(w,s,h,people,dt)` / `fencing.Draw(w,s,h,people,dt)` **after** updating local positions, refitting and culling all people, on every view including non-walking views. `s` is the displayed ship; `dt` is seconds. The caller still owns the root position, camera, snapshot interpolation and reflected Flight X. Do not add a second bob or a second pose pass. Reset with `fencing.reset()` / `fencing.Reset()` before scene/session teardown and before releasing the yard or Livery cache.
- Only existing personal `cutlass` and `bullet` signals animate attacks; no guessed shots, audio, rules, command or network changes. The blade bevel centre or coil-lock cap is mapped by the same wrist as the fingers and guard. Gun aim uses the current posed chest in shooter coordinates and the 111 mm bore offset. Crew have a glove, not a fabricated sidearm.

## Geometry and ownership

`Art/Harbor/raiders.py` emits whole parts in submission order. `forge.py` deduplicates vertices, **not** the order of triangles within a finish. `bind.py` tags the original boot, sleeve, hand, weapon, coat and sash submissions without writing to Art. It proves each indexed vertex has exactly one owner and compares every vertex, normal, UV and index with both shipped streams. Runtime vertex counts and index checks guard against a changed topology. Unknown/unsupported shapes keep the original rigid fallback. If Harbor is intentionally reauthored, review the pivots and sockets against `raiders.py`, inspect `bind.py --js` / `--cs` output, update both literals and rerun all checks. Never regenerate the locked art for this.

One immutable grouped skin per used template (native: per rank), with the original shared material slots. Each moving hand has 16 local transforms, one influence per vertex. The shoulder shells, tassels and Livery remain seated on the torso; coat halves and front sash have their own pivots. There is no mesh slicing by position or per-frame vertex upload. In Unity the source mesh is non-readable; read the existing HBR1 resource once when a rank first needs to move, retaining UVs and recalculating tangents on the private skin. The skin is hidden after recovery and the original renderer resumes. A never-moving actor does not create a skin. On view departure release per-hand objects/bone textures and trails; retain reusable rank meshes only until stage reset. No Harbor or Livery resource belongs to the rig.

## Reproduce offline from `D:/space pirates`

```text
python -B Tools/PoseRig/bind.py
node --test --test-reporter=spec Tests/Fencing/motion.test.mjs Tests/PoseRig/pose.test.mjs
node Tests/Livery/flight.mjs
python -B Tests/PoseRig/native.py
node Tests/PoseRig/render.mjs
```

`native.py` calls the installed Roslyn directly against the Unity managed and cached HDRP references, standalone and with Harbor/Livery. It then runs the actual C# simulation types, Harbor reader, Livery and Fencing with a recording scene boundary and a managed quaternion adapter. It checks the non-readable originals are untouched, validates skin streams and release, and compares joint matrices, ownership and FX origins with an independent Flight replay. Temporary binaries stay under `Evidence/PoseRig` and are removed. The three `.pose` files are captures, not runtime inputs.

`render.mjs` runs muted, offline, isolated Chromium on SwiftShader with only local in-memory routes. The cabin shots use the real cabin layout at z=4, GLB finishes and preview lights. The Flight row runs the actual skinned renderer. The managed row projects HBR1 vertices with the recorded C# transforms, Livery.Cut geometry and captured FX vertices, mirrored for the Unity camera. A dark depth artifact from the long caulking triangle at the centre hatch in this software renderer was isolated with **actors hidden**; z=4 avoids that occluder without editing the cabin. Only the poses are under test, not production lighting, the postprocessor, shader stripping or hardware performance.

- `Evidence/PoseRig/gameplay.png` and `crew.png`: 1:1 crops at settled 896×504 cabin camera distances (Flight 56°, native 58°).
- `joints.png`: separate closer inspection with FX hidden; `flight.webp`: silent 640×360 Flight replay. The four full-width Captain PNGs show uncropped strikes.
- `pixels.json`: paired controls match camera, original root lean/scale, outfit and scene. Both omit trails. Changes above a summed RGB difference of 64 measure actual articulating geometry, not flashes. Zero extra colour draws/triangles for the rig; settled samples must match the original exactly.

These checks do **not** run a Unity player or render HDRP. Final player QA: walk with WASD below, on deck and under the keel, check Space / ranked F at an opponent, return to station, replace rank, then leave the session. Confirm no ghost original mesh or lingering blade, correct Lit finishes/shadows, and no retained per-hand objects after teardown.
