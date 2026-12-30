# 118 · Incoming shots from the watch

[Before / after, native crops](Incoming.png) · [Last three frames before impact](LastFrames.png) · [Full far view before](Far-before.png) / [after](Far-after.png) · [Lookout](Lookout.png) · [Cannon](Cannon.png) · [Raid obstruction](Gate.png)

**Only the distant gold repeater head changed.** Both production Salvos modules sample a slightly narrower area of the existing texture on the same three cards. The inset is zero through 110 m from the observing ship, ramps linearly to 8% per edge at 300 m and then stops (at most 19% wider texture detail). No extra geometry or light, no target-specific marker, no change to muzzle, wake, gain, atlas, culling, depth, observer rules or flight. Cannon and true close-range lookout fire were already distinct.

## First frame received by the target

High, 1600 × 900, Chrome WebGL D3D11, current sight and HTML. Each number is the count of pixels within 12 px of the real projected head whose strongest channel differs from that version's round-off control by at least the specified amount. The control keeps the firing flash. This measures contrast, not player recognition.

| Launch / separation | Δ ≥ 24 before → after | Δ ≥ 60 before → after |
|---|---:|---:|
| Repeater, battery 510 m | 11 → 11 | **2 → 8** |
| Repeater, battery 400 m | 13 → 16 | **6 → 11** |
| Repeater, battery 200 m | 37 → 45 | 29 → 30 |
| Repeater, lookout 102 m, three send phases | 104 / 126 / 170 unchanged | 82 / 89 / 136 unchanged |
| Cannon 100 / 200 / 400 m | 390 / 157 / 55 unchanged | 303 / 116 / 40 unchanged |

Of 64 unobstructed frames above 110 m in the 400/510 m approaches, 63 gained strong pixels, one tied, none lost. The corresponding SwiftShader replay had the same split and 2 → 7 at 510 m. Lean 1280 × 720 still has a small first glint at 510 m (2 → 3 at Δ ≥ 24; one strong pixel both times). At 266 m over the planet the repeater gained 19 → 24 daylight and 10 → 11 night-side pixels at Δ ≥ 24. The night-side first frame remains weak; at the next tick it has 23 strong pixels. No global glow increase.

**Obstructions are not dimness.** On the 102 m shot received three ticks after launch, the last clear head at 18.8 m had 452 strong pixels. One tick later the lower controls cover its centre: 454 before HTML, 12 after, both versions. The 100 m cannon still shows 361 strong pixels on screen at 9.2 m and then leaves the viewport. In the Keelwing Raid opening a berth gate crosses the head ray for 13 of 15 pre-hit ticks, initially about 18.4 m from the camera. Some edge light remains, but ticks 668–670 have no strong signal. Nothing is drawn through the gate or on top of controls.

## Verification and cost

- 18 actual hits recorded from in-memory sessions; 663 paired CPU draws, 42,052 vertices, worst C#/JS positional difference under 0.80 mm. The original 14-case tape retained identical packets, hit ticks, trajectories and vertex positions before/after. Only the 12 repeater-head vertices' texture coordinates changed where in range. In the separate 140,216-vertex volley, no XYZ changes and 432 U + 432 V changes; atlas and simulation traces identical.
- The prior SalvoSight outgoing helm apertures reproduced **both** before and after: day/night repeater 146/234, cannon 451/453 at Δ ≥ 24. They are not target-view results. The current incoming comparison used the real source Ocean, Readout and 47° watch; the source and art digests match within each A/B pair except `src/salvos.js`. The centre scope hashes, draw counts, triangles and projection histories matched. No changed pixels in the paired off-control head apertures. No velocity entry on WebGL; managed `ForceNoMotion` retained.
- Existing hardware colour, taper, hit, guidance/dropout and quiet-frame checks passed. All seven reference studio stills and all five isolated round images were byte-identical before/after; 56 projected windows passed. The old 96-shot stress fixture needed its per-mount cooldown accelerated in the **scratch copy only**. No assertion was changed. Forced software rendering of the separate studio suite misses its existing >24 laser gate in **both** versions (24; hardware 27).
- 96-shot fixture: 1 active draw / 0 idle, 7,520 triangles, 300,800 upload bytes, no extra raster footprint, 0 managed bytes allocated over 2,000 warmed draws. Native 720p FX-only run including readback: 0.560 → 0.547 ms/draw over 60 draws per version. Single samples, not a speedup claim or full-stage timing. Managed code ran under .NET; no Unity player or HDRP screenshot.

A [five-case repeat after the HUD update](hud-recheck.json) reproduced the same projected positions, scope hashes and first-frame composite measurements.

[Per-tick data](frames.csv) · [Inputs and paired checks](capture.json) · [Original exposure and contract comparison](contracts.json) · [Reproduction and field definitions](../../Tests/BallisticGlow/README.md)
