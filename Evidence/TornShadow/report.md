# Solar Cutthroats / Flight — light through torn curtains

**45 failures with 04.4 `ships.js`; 45 passes with current `ships.js`.** [Before and after, original-size pixels](fixed/comparison.png) · [Frozen data](frozen/result.json) · [Fixed data](fixed/result.json) · [Comparison](compare.log)

![Two real cuts, the shadow mask, receiver and repair](fixed/comparison.png)

## What changed

Three r174 renders Flight’s directional sun through a separate RGBA-packed depth shader. The old camera-only discard never ran there. `Playtest/src/ships.js` now inserts one sheet-local cut formula into both shaders, preserving the prior `onBeforeCompile` receiver and renderer, Earthshine, Eclipse, the visible rim and `perforated-cloth-v3` key. The shadow variant uses `<alphatest_fragment>` rather than the absent `<color_fragment>` and has its own stable key. No geometry, simulation, wind, assets or prior releases were changed.

Each wounded fore/aft bank lazily shares one depth material across its curtains and the same eight live hole vectors as its visible materials. After repair it returns to Three’s default depth path and retains that material for reuse until unrig. The probe saw one additional live depth program at peak and none after each vessel teardown. No added draw calls or triangles were measured. These are resource and submission counts, **not** FPS or hardware timings.

| WebGL measurement | Frozen module | Fixed module |
|---|---:|---:|
| 20 named curtains × near/far: passing | 0/40 | 40/40 |
| Newly transparent camera pixels still writing shadow depth | 195,552 | 0 |
| Newly transparent pixels with receiver crossing the light threshold | 1 | 195,550 |
| Split Ghost: mismatched pixels, near → far → near | 5,027 / 4,989 / 5,027 | 0 / 0 / 0 |
| Full 02 wing: High 1536, illuminated through the opening | 0/1,455 | 1,455/1,455 |
| Full 02 wing: Cinema 3072, illuminated through the opening | 0/5,791 | 5,791/5,791 |
| High / Cinema color + shadow submissions | 86 / 79 | 86 / 79 |
| High / Cinema color + shadow triangles | 232,092 / 224,770 | 232,092 / 224,770 |

All 42 camera alpha hashes matched the corresponding frozen captures. All 42 intact → cut → repaired cases restored **every RGBA byte** of the camera, packed depth and receiver crops at the same held frame. The 24 PixelSkull test alone had 5,023 visible opening pixels: 5,023 blocked before, none after; receiver red at its center changed from 0 → 0 → 0 to 0 → 254 → 0. [Frozen](frozen/proof.png) · [Fixed](fixed/proof.png)

The full 02 hull used `Orrery.frame` and the actual sun direction, frustum, bias, and quality map sizes. Spar shadows remain inside the hole. The exact impact center lies on a spar, so the open control samples 45 cm up and right in the light’s image plane; the center separately must remain occupied. The opening went from blocked to `[255,255,255,255]` in the shadow map, with receiver red 0 → 254 → 0, at both qualities. An early probe incorrectly expected full transmission through the center spar; the final paired probe checks both the blocker and open cloth. [Frozen](frozen/hull.png) · [Fixed](fixed/hull.png)

## Controls, residuals and scope

- Offline Chrome 159.0.8154.113, ANGLE SwiftShader WebGL 2, Three 174. Real `Shipyard.load` and `Vessel.frame`; local interception only, no listener. Only `Playtest/src/ships.js` differed among the 17 recorded non-library inputs. All 39 staged assets and the managed shot stream matched. The baseline is the 04.4 developer ZIP’s module in the same rendering harness, **not** a run of the released executable. Source SHA-256: `0c64cc66c7e1106d7a1d454753c516445a66c5db083e385ba53e412d8d8bd74b` → `451b3426e473f4f33df2c11f1c35e8e7bd5a0f082d76365ebe856ce0d6968f37`.
- Isolated tests align the light to each curtain’s measured normal, with 256² maps and one color + one shadow draw. The near mesh has physical wind; far is the staged coarse GLB. The camera is aligned with the light, and a white Lambert receiver behind the ship samples the held real PCFSoft map. The binary plate shows depth occupancy, not the raw RGB channels; per-contact packed values and map hashes are in JSON.
- The 195,686 opaque → transparent camera transitions include small wind-induced silhouette changes, not just the punched area. Of these, 136 (0.0695%) did not cross the receiver’s dark-to-light threshold (red <128 to >128) with PCF filtering and moving edges. **None** remained occupied in the fixed shadow map. No WebGL or page errors were reported. No player session, hardware performance test or native HDRP render was run.
- [Lifetime tests](lifetime-green.log): 6/6. Active and repaired banks, two ships, eight-slot cap, frame continuity, wind geometry identities and static streams, swapped and expired wrecks, and original compile hooks. All 114 watched private resources, including 44 depth materials, released exactly once. Failed initialization no longer leaves a scene root; a failed paint clone or wake rebind keeps the old rig usable on retry. [Failure repro](lifetime-red.log) · [Missing-paint repro](null-red.log) · [SceneShift](scene-shift.log): 232 poses, 80 swaps, 1,368 wake checks using the eight approved GLBs.
- Unchanged `Unity/Assets/Scripts/Client/SailDamage.cs` was executed with the real simulation and an isolated managed recording boundary: 57 real shots on each tier removed 21,146 near and 3,142 far triangle instances across the trials. Held contacts, native wind handoff, repair and template restoration passed. No Editor, Unity binary or Unity source changes.

[Reproduction steps](../../Tests/TornShadow/README.md) · [Frozen run, expected exit 1](frozen.log) · [Fixed run, exit 0](fixed.log). `iterations/` holds the initial pre-patch red and intermediate harness diagnostics, not the final comparison.
