# Sail impact placement

**57 live weapon hits, 114 near/far placements. All 114 hit the nearest rendered patch on both Unity skins and passed the Flight cutout test with the caller diff loaded in memory.** This is CPU evidence, not a native player build or an integrated Flight release. `ships.js`, `CombatArt.cs`, Renderer, simulation, assets and other tests were not edited.

## Parent handoff

From `D:/space pirates`, review [ships.patch](ships.patch) and [CombatArt.patch](CombatArt.patch). Both passed `git apply --no-index --check` against the parent’s `rig` / `Rig` revisions. The parent can apply them with `git apply --no-index Evidence/SailTarget/ships.patch Evidence/SailTarget/CombatArt.patch` then run `python -B Tests/SailTarget/check.py` with **no** overlay. If other edits overlap these hunks, preserve those edits and transplant the following:

- **Flight:** import `{pointOnCloth}` from `./cloth-hit.js` and remove the old local function. In `Damage`, keep `mesh` and add `this.rest=[[],[]]`. On every `Curtain_` collected, `this.rest[j].push(o.geometry)` **before** flutter binds. Call `pointOnCloth(this.rest[i],b.at)` instead of the old three-argument call. These are immutable geometry references, not copies or `mesh.geometry` read after a gust. The helper reflects X once with `point(at)`. No scale or current section/world transform enters the search. Create a fresh `Damage` for each LOD as in the current `rig`; near uses `canvasWind.update`, far calls `damage.update` directly.
- **Flight shader:** the varying must be `hullLocal=position;` instead of `invShip * modelMatrix * vec4(transformed,1.)`. Clean near/far vertices are baked in ship-local coordinates and `CanvasWind` holds the cut rim at rest. The patch removes the now-unused shader uniform, bumps the program key, and uses the existing inverse only to pose a copy of the repair marker through `bank.matrixWorld`. Keep `anchor` in rest space for pins and keep the deck outlet override first.
- **Unity:** `SailDamage.Point` remains a rest-space point for `CanvasWind.Pin`. The parent’s current `tears=new SailDamage(model)` before `new CanvasWind(model,tears)`, `canvasWind.Update` near / `tears.Apply` far and wind-before-tears disposal are already correct. The small `CombatArt.patch` is for `Craft.Wound` only: return `root.InverseTransformPoint(bank.TransformPoint(p))` for the external sail repair marker so it follows a moved section. It is not needed to cut the triangles. This diff was applicability-checked, not run in a player. No Renderer change is required.

## What changed and what failed first

`SailDamage.cs` and `Playtest/src/cloth-hit.js` project the actual local `Breach.at` to the closest **triangle** on clean curtains within its authoritative bank. Vertex snapping alone is unreliable, especially on reduced meshes. Both fleet formats store rest coordinates in ship space. No new geometry, UV channel, damage magnitude, radius, collision rule or packet field is required. Unity keeps the previous ragged centroid test, but also removes faces containing the puncture within 0.1 mm so a coarse triangle cannot cover it from either side. All edits remain on the existing private torn mesh.

| Keelwing lance hit | Original near offset (m) | New near (m) | New far (m) |
|---|---:|---:|---:|
| WingForePort | 3.50794 | 0.03865 | 0.01298 |
| WingForeStarboard | 3.45017 | 0.03683 | 0.00893 |
| WingAftPort | 3.93729 | 0.03383 | 0.00321 |
| WingAftStarboard | 3.84848 | 0.03215 | 0.00613 |

These offsets are distances from the simulation proxy to rendered cloth, not unresolved in-plane error. Across the suite the maximum measured client-to-client anchor difference was 0.00000236 m or less; maximum proxy-to-anchor distances were 0.14983 m near and 0.14421 m far. All tested repairs completed, restored indexes and cleared punctures. The posed Flight scanner matched the bank-transformed point; deck repairs still used the outlet.

- [Initial baseline](baseline.json): 52 actual shots, 104 placements. 33 lacked one or both Unity faces cut and 41 missed at least one Flight discard under the tested poses. The same 104 contacts recur unchanged in the final run.
- [Additional off-centre regression](far-regression.json): after triangle projection alone, four of five deliberate light-packet trials failed on far Unity meshes. Both aft wings left one face, Razor and Scimitar left both. The containing-face fallback fixed those four without enlarging the radius.
- [Final placement measurements](results.json) and [live orders/contacts and repair timing](shots.json): 20 directed lances, 20 directed lookout shots, eight untrimmed `sailHits` locks, four lower-wing root shots and five off-centre lookout shots. All 20 curtains across designs 02, 05, 10 and 24 were tested. The CPU run included warm flutter, posed banks, repeated snapshots, actual Flight LOD swaps in both directions, repair markers, UV checks, disposal and recovery. [Reproduction and scope](../../Tests/SailTarget/README.md).

**Existing mirror warning:** `Tests/CrestSafety/damage.py:37–61` still hardcodes the old 0.36 vertex lookup and centroid-only cut. Do not interpret its stale output as a rerun of this fix. No old suite or evidence was modified.
