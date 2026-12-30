# 10 / Shearwater — Firewake deck refit

**Deck blade and repair scanner clear.** [Plan comparison](clearance.png) · [Mounted proof](../../Art/Heraldry/10/proof.png) · [Revised source GLB](../../Art/Heraldry/10/10.glb)

The old triangular return flanges continued at mounting depth all the way out to the feather tips. The captain’s steel and ice edges crossed the upper vane’s umber underside. The scanner grazed the middle vane’s last return. The new dies retain full-depth roots, camber the aft shoulders outboard, and taper to folded lips on both cheeks. The dark ground and raised inlay follow the new curvature. No scale change, missing faces, visibility trick, collider, station movement or change to gameplay.

## Contact replay

[Saved cases](../../Tests/FirewakeFit/cases.json) are the unrounded ship-10 records from [CrestSafety](../CrestSafety/report.md), with the original source digest. [Before](before.json) reproduced the actual failures using the [archived mesh](before.glb); [after](after.json) used the revised source GLB without relying on a stale client bake.

| Check | Original | Revised |
|---|---:|---:|
| Captain bind contacts (both clients, ice and steel) | 4 | 0 |
| Flight `Fencing` posed contact at the two walk stops | 1 | 0 |
| Unity scanner boxes at recorded ticks | 18 | 0 |
| Flight scanner boxes at recorded snapshots | 5 | 0 |
| Same five, independently checked against Flight `Debris` meshes | 5 | 0 |
| Outlet sweep candidates across all 1,439 distinct trial positions | 2 | 0 |

The captain stops are at (±1.9976, 2.1, 15.4) m. The original Flight contact was on the port side, the Unity bind contact on starboard. Nose outlets are at (±1.8241999, 2.12, 14.8) m, including Flight frame 8505. The original blade witness points are now 0.215–0.226 m from the casting; this is separate from the minimum swept margins below.

`check.py` measures every crest triangle against the **whole reachable XZ regions** from `Navigation.WalkBeam` and `Damage.Hit`, not just stops or sampled timings. It ignores height, making the test conservative. From the minimum horizontal separation subtracting the largest revolving radius leaves **0.152 m for any captain bind heading**, **0.030 m with the conservative idle/walk tilt and height bound**, **0.277 m for any scanner phase** and **0.585 m for the applicator body** (rounded). The walk bound covers ordinary movement, not melee attacks, recoil, flinch or wreck separation. Flight’s five scanner snapshots are a second verification, not five extra cases.

## Mounting and visual weight

- The 72 bow and 24 stern castings are closed, consistently wound and connected to their own ship roots by physical contacts or seated neighbouring pieces. Same Bow and Stern hierarchy, five opaque finishes, ten draw groups and 5,292 triangles. The source regenerates byte-for-byte.
- Only 250 triangles changed position, solely in lateral depth. Every per-material triangle’s Y/Z profile and the full three-axis bounds are identical. Stern geometry, normals and indices are unchanged. No change to the blade clutches or bird’s face.
- [Visible crest coverage](projection.json) relative to the original: 99.92% port cheek, 99.05% starboard cutter view, 100% transom, 99.32% whole ship. Same cameras and depth-tested hull per pair, 1680 × 945 CPU samples, before plate resampling. The illustration uses studio shading, not the runtime renderer.
- The complete tapered plank and station prisms pass. All seven measured axis minima match the original: battery 6.096951 m, neutral lance 0.425032 m, visual ports 0.466616 m, trim hardware 3.637414 m, trim wake 3.775796 m, drives 8.856639 m, auxiliary 9.499594 m. Standing visor reserve remains 0.252298 m.

## Fire and relief are separate findings

[Private single-design trials](trials.json): 2,392 command-driven launches including 476 deliberate end-grid probes, 2,096 simulated impacts, 1,001 sight lines, seven zone repairs and 54 timed scanner jobs. No added crossing trajectories, no gun crossings, no newly obstructed sights, and no ordinary incoming, lookout or lance shot hit a crest **before** the original ship.

- The previous 15 lookout and 13 lance centrelines still cross relief **after** existing hull or blade geometry. Six saved lookout intersection points shifted, none became first. The unmodified audit counts crossings irrespective of surface order.
- On the deliberately aimed end grid, 33 crossings remain, 19 crest-first (16 without a simulated hit). All 33 recorded intersection locations are unchanged. These are visible faces of the relief, not evidence of a blocked station or a new simulation collider.
- The original width/launch audit still finds 40 visual packet overlaps including 12 without a centreline crossing. All 24 saved lance launch candidates intersect both the legacy elongated sphere and Flight’s current translucent `Salvos` geometry at launch, before and after. FX triangles do not measure opacity or imply that a snapshot displayed that pose. This is **not** a blanket clean result for the shared strict crossing suite.
- The Flight integration changed during this work: at verification the shared `Tests/CrestSafety/flight.mjs` still referenced `fx.shots.get`, which no longer exists on `Debris`. The private probe tests the old shape separately and limits `Salvos` to its live draw range. No shared test or client source was changed here.

## Reproduce from the project root

```text
python -B Art/Heraldry/10/fit.py
python -B Tests/FirewakeFit/check.py --before --save
python -B Tests/FirewakeFit/check.py --save
python -B Tests/FirewakeFit/trials.py
python -B Tests/FirewakeFit/plan.py
python -B Art/Heraldry/10/review.py
```

The `--before` control intentionally exits 1 after confirming the saved failure. Other commands should exit 0. `trials.py` narrows only the ship enumeration in a disposable copy of the canonical trace and runs Roslyn privately below `Evidence/FirewakeFit`. `review.py` uses the project’s CPU rasterizer and unchanged hull; no editor, GPU, global build or client kit compilation. The parent owns rebaking and client verification.

Revised GLB SHA-256: `90af0fe8dcccf8ebff9ae2f147a8cdfeb98644a15f7724835b3888d7b2f55ec1`.
