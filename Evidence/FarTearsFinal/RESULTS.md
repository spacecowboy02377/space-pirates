# FarTears — production handoffs

**Both clients passed every swap and coverage check for the same 2,978 sail hits.** The Flight triangle projection passed as delivered. Unity still had low-overlap cuts, mismatched front/back edges and cuts that changed when another wound was patched. Only `SailDamage.cs` needed a production change.

## What moved

The original coverage gate rejects swaps, missing through-cuts and area-weighted near/far intersection over union (IoU) below 0.50. It is unchanged. At UV grid 480:

| Source | Swap failures | All failures | Median IoU | Largest cut-centroid displacement |
|---|---:|---:|---:|---:|
| [Historical Flight, .36 sampler](../FarTears/checked/grid-480/report.md) | 15 | 359 | 0.700 | 4.894 m |
| [Flight as delivered](landed/grid-480/report.md) and final | 0 | 0 | 0.921 | 0.117 m |
| [Unity as delivered](landed/grid-480/report.md) | 0 | 93 | 0.697 | 1.022 m |
| [Unity final](final/grid-480/report.md) | 0 | 0 | 0.746 | 0.633 m |

[Grid 240](final/grid-240/report.md), [480](final/grid-480/report.md) and [720](final/grid-720/report.md) each compare 5,956 client/hit pairs with zero failures. The native minimum is close to the limit: `05-11-6-37` measures 0.504956 at 480. An [independent triangle-intersection check](analytic.py) on both windings, registered by UV island, found [95 → 0 below 0.50](analytic-iou.json) without sampling; minimum 0.233070 → 0.505543. Two extra borderline failures before the fix are the difference between exact clipping and grid sampling.

**Residual movement is not zero.** At 480, 95th-percentile centroid shifts are 0.061 m Flight and 0.320 m Unity. The largest remaining native change is `02-08-5-14` on Moonwake: 0.633 m of centroid movement with only 0.006 m of anchor motion, IoU 0.656. The previous worst native case, `05-00-6-32`, improved from 1.022 to 0.239 m. The largest anchor shift on either client was 0.200 m, `24-05-5-34`. There were four Flight and ten Unity side-majority changes near center; none crossed 60% on both sides, switched dominant panel or lost overlap. See [all cases](final/grid-480/coverage.csv) and [reproduction inputs](final/grid-480/repro.json).

## Fix and trade-off

- Rank nearest clean triangles relative to the hit before rounding back to ship-local coordinates. Maximum cross-client anchor discrepancy over both tiers fell from 297.56 to 9.98 μm or less, including 191 Wing hits (Wing maximum 1.32 μm or less). This is client agreement on a given tier, not distance to the simulation point.
- Use Flight's nominal radius `0.86 + 0.044 × loss`, symmetric face centroids and an exact contact test. For under-resolved small cuts, the rim can include up to one third of a face's centroid-to-corner reach, bounded by 0.25 m extra and 1.70 m total. Removing index-based noise fixed unpaired edge faces on 2,973 hits and stopped other cuts changing when indices were removed. No new vertices, changed UVs or dependency on the other tier.
- Coarse Unity triangles still produce larger light cuts. Mean native area across all hits went from 9.44/9.42 to 10.67/10.72 m² near/far (Flight 10.42/10.36). At loss 9 the final means are 5.43/6.00 m² versus Flight 4.36/4.33. These are removed surface areas, not projected screen areas.

## Verification and replay

- The [hit tape](final/hits.json) is byte-identical to `checked`: 8,748 real fire commands, four weapon types, hulls 02/05/10/24, 20 named curtains. SHA-256 `c210f0eec3dd83f3cf9d594ac3349f8aa2d64bb495fd615026d8bdc657716bcc`. [Final inputs](final/sha256.json); original checked evidence left in place, read-only.
- Every hit traversed the real remote [Vessel.frame](final/handoff.json) and [Craft.Draw](final/native-handoff.json) at 290 → 291 → 226 → 225 m. The probes compare each live tier to independent captures on the outgoing, first swapped, held and first return frames, then check repair. Both wound orders, their simultaneous union and partial/full repair were checked on every native curtain and tier. All 10 FarTears tests passed, including exact clean stream equality to checked.
- The separate [SailTarget run](precision-final/integrated.json) passed all 114 near/far placements from 57 shots, including 28 Wing placements. All hit faces had both windings cut; no scanner drift. Maximum cross-client discrepancy was 1.73 μm.
- [Managed CPU check](cpu/timings.json): ten samples per version/tier, alternating process order, 2,978 cut-and-clear cycles per sample. Median near 149.05 → 112.80 μs, far 28.82 → 22.85 μs per cycle; allocations decreased on both. A held revision made zero index writes and zero measured allocations over 100,000 calls. This is .NET 8 with a recording mesh boundary, **not** Unity frame time, a GPU benchmark or rendered-image evidence.

See [probe boundaries and commands](../../Tests/FarTears/README.md). From the game root:

```sh
python -B -m unittest discover -s Tests/FarTears -v
python -B Tests/FarTears/run.py --replay final --grid 480
python -B Tests/FarTears/run.py --replay final --grid 720
python -B Tests/FarTears/run.py --replay final --grid 480 --case 02-08-5-14
python -B Evidence/FarTearsFinal/analytic.py
python -B Evidence/FarTearsFinal/cpu/measure.py
```
