# FarTears · LOD handoff findings

**Flight Test: 15 transition failures on 2,978 distinct simulated sail hits. SCF2: 0 on the same swap gate.** The stricter half-overlap test still fails on both. All measures below compare *the same breach at near vs far*, not its alignment to the projectile. This is a CPU test of static ship geometry and renderer damage logic, not a screenshot test.

[15 compact stage inputs](stage-inputs.json) · [Exact firing commands + both results by key](checked/grid-480/repro.json) · [All 5,956 comparisons](checked/grid-480/coverage.csv) · [Per-hull table](checked/grid-480/report.md) · [Test protocol](../../Tests/FarTears/README.md)

## What changed sides?

A crossing anchor is not necessarily a crossing hole. Count the area removed on each side of ship-local X=0. Port is negative. In `checked`, **85 GLB** cuts changed their majority side (46 on 02, 39 on 24); **10** had at least 60% on the original side and at least 60% on the other after the swap. None reached 75% each way. SCF2 had **9** small majority changes (3 on 02, 6 on 24), none at 60%. No majority flips occurred on 05 or 10. If counting only native triangles missing on *both* winding skins, 11 native cuts changed majority. The CSV distinguishes these metrics from X-sign changes of the anchor (67 GLB / 1 SCF2) or actual removed-area centroid (78 / 11).

The first ten rows are the **clear side changes**. The other five are **displacements**, not port/starboard swaps: four changes of dominant named curtain and four zero-overlap events, with three cases in both groups. Physical shift is between the cut centroids, not anchor displacement. Names omit `Curtain_`.

| Case | Near → far | Port area near → far | Shift (m) | Weighted IoU |
|:--|:--|--:|--:|--:|
| `02-02-3-48` | Moonwake → Moonwake | 63.5% → 29.3% | 0.75 | 0.440 |
| `02-05-5-44` | Moonwake → Moonwake | 33.4% → 60.8% | 0.76 | 0.521 |
| `02-05-6-56` | Moonwake → Moonwake | 64.1% → 39.7% | 0.87 | 0.576 |
| `02-10-3-67` | Moonwake → Moonwake | 33.4% → 60.8% | 0.76 | 0.521 |
| `24-00-6-43` | PixelSkull → PixelSkull | 36.6% → 74.5% | 0.77 | 0.405 |
| `24-04-6-55` | PixelSkull → PixelSkull | 24.2% → 63.8% | 1.03 | 0.405 |
| `24-04-6-64` | PixelSkull → PixelSkull | 35.7% → 63.2% | 0.97 | 0.542 |
| `24-05-6-55` | PixelSkull → PixelSkull | 30.6% → 61.0% | 0.97 | 0.498 |
| `24-06-6-56` | StaticCrown → StaticCrown | 38.0% → 64.8% | 0.64 | 0.480 |
| `24-09-6-28` | StaticCrown → StaticCrown | 33.3% → 60.4% | 0.57 | 0.527 |
| `02-01-6-24` | Moonwake → Moonwake | 100.0% → 100.0% | 4.22 | 0.000 |
| `02-07-6-58` | Topsail → Moonwake | 0.0% → 1.1% | 3.72 | 0.004 |
| `05-02-5-67` | Razor → Jib | 0.0% → 0.0% | 3.97 | 0.000 |
| `05-05-5-13` | Razor → Jib | 0.0% → 0.0% | 4.68 | 0.000 |
| `05-10-5-56` | Jib → Razor | 0.0% → 0.0% | 4.89 | 0.000 |

## Reproduce

Use a stationary remote ship 2 at `(0,1250,0)`, forward `(0,0,1)`, sailing and unhidden. Take `design`, `frame`, `holes` from one [case](stage-inputs.json); eye distances **290, 291, 226, 225 m** should produce near, far, far, near. Each case uses an independent world: clear holes for one update before another case (every breach ID is 5). For `24-04-6-55` use `zone=6`, `loss=17`, `at=(1.4601572,15.114371,-0.6968446)`. For `05-10-5-56` use `zone=5`, `loss=31`, `at=(4.8605833,11.464806,9.654254)`. These values are in simulation coordinates; the JS client reflects X itself. To rerun in `D:/space pirates`:

```sh
python -B Tests/FarTears/run.py --replay checked --grid 480 --case 24-04-6-55 --gate swap
python -B Tests/FarTears/run.py --replay checked --case 02-00-3-04 --gate swap
python -B Tests/FarTears/run.py --name stage-recheck --stage Evidence/Builds/Stage-I --gate swap
```

First is red, second is a green control. Use a new `--name` after each source edit. Stage selection supplies the GLBs, not bundled JS.

## Interpretation and controls

- [`checked` JS](checked/source/Playtest/src/ships.js#L26) still multiplies lateral aim by `.36` and picks a nearest vertex independently on each tier. The [live Vessel handoff](checked/handoff.json) reproduced the cold-tier uniforms on every first frame and return, so the discrepancy does not require a stale damage revision. The GLBs and SCF2 assets have matching static vertices, winding and UVs after format conversion.
- The [initial native capture](before/grid-480/report.md) had 29 swap failures, including 17 instances with no matching through cut on the far mesh. The [checked native source](checked/source/Unity/Assets/Scripts/Client/SailDamage.cs#L48) uses closest points on triangles and opens the triangle covering the center. On the byte-identical hit tape this removed all native swap failures. **It did not eliminate shape changes**: `05-00-6-32` has only 0.0024 m anchor motion but 1.02 m centroid motion and 0.233 IoU on Scimitar.
- At grid 480, 354 GLB and 93 SCF2 comparisons fall below 0.50 IoU. The full gate (swap or low overlap) rejects 359 GLB and 93 SCF2. At [grid 240](checked/grid-240/report.md) six borderline full-gate decisions differ; every majority, clear flip, panel switch and swap-gate decision agrees between grids. This is quadrature, not exact GPU rasterization.
- 8,748 firing commands, four weapons, both firing sides, fore/aft actual hits on all four designs. All 20 curtains were the dominant cut in at least one case on each tier and client. [34 separately registered UV islands](checked/grid-480/curtains.csv), including overlapping streamers; 4,559,252 sample addresses before winding expansion. Staged H GLBs matched Stage I byte for byte when checked. [Frozen source and input hashes](checked/sha256.json). No game or build files were changed.
