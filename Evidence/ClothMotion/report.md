# Flight • deforming curtain history

**Reproduced before the source edit, then passed on WebGL 2.** Chromium, ANGLE / D3D11, GeForce RTX 3080, Three r174. The isolated 256×144 fixture runs the real `Optics` colour, velocity, temporal, glow and presentation passes. No client or editor build, server, saves or external assets. `before.json` records the failing run; `after.json` records the corrected run. Both include source digests. CanvasWind changed independently between runs; all 40 expected screen vectors and previous depths still matched exactly at the recorded precision. The optics digest was unchanged.

## Defect and correction

`Motion` used only matrix changes to choose moving surfaces, and transformed the **current** vertex by both the old and new matrices. A stationary rig therefore missed cloth motion completely. With a moving deck the blur followed the deck, even where the cloth cancelled it.

Only `Playtest/src/motion.js` changed in the renderer. Dynamic `Curtain_*` meshes get one local position sample per mesh, never an attribute attached to the source. The private velocity geometry borrows current positions and indices; the vertex shader projects prior local positions through the prior model and camera. The sample advances **after** drawing, only when the source position version changes. Held panels keep the rigid/camera path. The original velocity format, depth gate, jitter, TAA and shutter are unchanged. `CanvasWind` selects the near geometry; no second range test or simulation clock was added.

## Readbacks

Real `Art/Shipyard/Web/{02,05,10,24}.glb` position, normal, index and UV data; isolated curtain meshes with a solid test material and `CanvasWind.update` at 30 m, simulation ticks 69 to 72. At a moving knot on each panel, a CPU ray through the current jittered pixel recovers triangle weights. Applying those weights to the saved previous mesh and projecting through the previous transforms provides an independent expected velocity and old depth. One probe per panel in each configuration, not a claim about every pixel of a complete game scene.

| Configuration | Active samples before → after | Worst screen-vector error, px before → after |
| --- | ---: | ---: |
| Fixed deck and camera | 0/20 → 20/20 | 1.996471 → 0.001596 |
| Rotating and translating deck, moving camera | 20/20 → 20/20 | 1.987697 → 0.003161 |

Worst corrected prior-depth error: 0.001874 m. No WebGL or browser errors. A second fixture uses two same-named, independently deforming grids with pinned edges. Their interiors are compared to equivalent rigid translations in the resolved linear HDR history (`post.b`), including the shutter. Mean absolute RGB differences use both 24×24 interior patches. The images enlarge one patch per case, with the reference below.

| Synthetic case | Worst vector error, px before → after | Mean temporal difference before → after |
| --- | ---: | ---: |
| Fixed | 4.472136 → 0.002517 | 0.137957 → 0 |
| Moving deck + camera | 4.474317 → 0.004216 | 0.116479 → 0 |
| Tracking camera | 4.472570 → 0.002517 | 0.137957 → 0 |
| Local motion cancels deck | 8 → 0.000970 | 0.074012 → 0.000189 |

[Before](before.png) · [After](after.png) · [Original rigid QA readback](Temporal.json)

## Cost and lifetime

Six visible Secondhand Ghost panels, 48 measured frames per condition after warmup. Counts cover the velocity pass only. Times are approximate median CPU submission µs/frame over batches of eight, **not** GPU frame times or full-client FPS. Browser timer resolution and machine load make small differences noisy.

| State | Draws/frame before → after | Extra position bytes/frame | CPU µs before → after |
| --- | ---: | ---: | ---: |
| Held, stationary | 0 → 0 | 0 | 12.5 → 6.25 |
| Gust, stationary deck | 0 → 6 | 134,328 | 6.25 → 62.5 |
| Gust, tracking moving deck | 6 → 6 | 134,328 | 12.5 → 31.25 |
| Moving deck, held cloth | 6 → 6 | 0 | 18.75 → 25 |
| Far, stationary | 0 → 0 | 0 | 6.25 → 12.5 |

History is capped at 96 meshes and 2 MiB of position data on the CPU, at most the same payload in VBOs. Overflow retains ordinary rigid handling. Twelve copies of the densest rig would use 1,611,936 bytes per side. Two 100-instance stress cases observed 96 small and 85 larger history buffers respectively; zero retained after removal. The lifecycle test counted GL allocations/deletions and covered occlusion, discarded fragments, stalled and held ticks, cuts, identity/index changes, other mesh types, transparent/hidden/off-layer panels, rest/near swaps, reset, resize and Lean. No borrowed buffers were deleted on reset and no test VBOs remained after cleanup.

## Rerun from the project root

```text
node Tests/ClothMotion/check.mjs
node Tests/ClothMotion/rigid.mjs
```

The second command runs `Playtest/qa/optics.mjs` via stdin, redirecting only its evidence directory into this folder. All existing assertions passed before and after. Use the default first command for current results; `--before` was used only on the original source.

**Integration boundary:** this source-level test directly supplies `CanvasWind` geometry. At inspection `Vessel.frame` still updated Damage without invoking CanvasWind. The owner of ship/stage wiring needs to ensure the live close-range geometry is supplied before `Optics.draw` and check a complete Flight scene after integration. No changes to those files or the installed player were made here.
