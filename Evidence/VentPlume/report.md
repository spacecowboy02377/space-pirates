# VentPlume  •  exterior pressure leaks, 04.4

**Recommendation: accept the two-file patch for native visual review.** It makes a real open puncture legible beyond the existing 220 m cutoff. No project or archive was changed. [Patch](VentPlume.patch) · [Reproduce](../../Tests/VentPlume/README.md) · [High](Hulls-High.png) · [Lean](Hulls-Lean.png) · [Motion](Keel-motion.webp) · [3× details](Contacts.png) · [Range](Range.png) · [Helm and occlusion](Angles-High.png) · [Shutoff](Stop-conditions.png)

![Four actual contacts, unchanged frames and raised-distance control beside the proposed vent](Hulls-High.png)

## What changes

04.4 already has pressure-driven ribbons, frost, swarf, low-air marks, patch weaving and seal effects. Simply extending the old 48-quad jet repeats fine debris at subpixel size and can extend repair or warning art. This change instead keeps the four sheets at the same throat and trades fine debris for four rolling condensation fronts and four ice splinters. It uses the existing atlas, depth, material, dynamic sheet and clock. It adds no scene object per hole, shader, texture, pass, gameplay field, light, sound or save change.

- Only remote, exterior open **skin** contacts in Bow / Hull / Stern / Keel with positive pressure qualify at long range. No new cabin, repair, drive, sail, wreck, or UI effects. The local view and remote views through 160 m are unchanged. At 160–220 m the lead contact blends over and secondary jets shrink. Old near tools and hazards reserve their slots first.
- At 220 m the primary reaches 12 quads. Beyond it, only the first eligible visible wound per ship uses a spare slot. A closing wound hands off to the next open one. Like existing BreachFX, this is **ship-centre range**, not camera range or mesh tier. Full size through 370 m, geometric taper to zero at 440 m; width and travel diminish with pressure. A dead, absent, docked or culled hull leaves no particle history.
- The socket remains the interpolated wound at `b.at`, with the existing 0.13 m outward bias. Direction is the game's side/keel basis, **not** a new triangle normal. A top-edge hit can partly overlap a curtain, a jet viewed along its axis is foreshortened, and a sail can completely occlude it. No screen-space correction, second emitter, through-wall pass or changed collision.

## Measured visibility

Seven near-full-pressure gun views (98.09 kPa, 36 ticks after an actual broadside hit) at 270–375 m: **784 → 2000** clear pixels on High (2.55×), **431 → 962** on Lean (2.23×). Every one increased. The first value is a stronger control than stock: 04.4 with only the 220 m check raised to 440 m. Both counts are against untouched stock. A clear pixel changes by ≥24 of 255 in any RGB channel after rendering. This measures signal footprint, not human recognition. All clear trial pixels were within 46.0 px of the projected contact. 26/26 duplicate-stock pairs were byte-identical. See [native full frames including scope](frames/) and [Lean angles](Angles-Lean.png).

| Contact / condition | m | High: raised → trial | Lean: raised → trial |
|---|---:|---:|---:|
| 02 / Hull | 270 | 173 → 312 | 84 → 126 |
| 05 / Bow | 308 | 155 → 439 | 89 → 230 |
| 10 / Keel | 347 | 176 → 379 | 104 → 190 |
| 24 / Stern | 375 | 130 → 240 | 66 → 104 |
| 24 / End-on jet | 318 | 53 → 219 | 34 → 121 |
| 02 / Earth | 335 | 27 → 166 | 16 → 52 |
| 10 / Steep | 321 | 70 → 245 | 38 → 139 |
| 10 / Free helm | 347 | 72 → 138 | 32 → 68 |
| 10 / Blocked | 347 | 0 → 0 | 0 → 0 |
| 02 / Last open | 270 | 153 → 224 | 83 → 82 |
| 02 / Sealed | 270 | 0 → 0 | 0 → 0 |
| 24 / Weak | 375 | 50 → 30 | 26 → 12 |
| 24 / Vacuum | 375 | 1 → 0 | 1 → 0 |

The 347 m keel [sequence](Keel-motion.webp) retains more clear pixels on **32/32** matched frames (raised 152–234, trial 339–409). Held world, actual 60 Hz FX and post; lossless native crops every third frame, no interpolation. The camera is stationary on purpose. The 10 kPa trial is **weaker** than the range-only control, then disappears at zero. At the last open tick the control also extends the robot weave and is one pixel ahead on Lean; the proposed patch does not extend that tool art. Tracking helm sees the player's own sail; the free helm sees the same leak at a camera range of 448.3 m. These are depth controls, not excluded failures.

[Separate 16-distance sweep](Range.png) of the same real keel contact, repositioned as a fixture: in High, 219.99 / 220 / 220.01 m gave **430 / 433 / 0** clear stock pixels but **936 / 936 / 937** trial pixels. At 370 / 405 / 425 / 439.99 / 440 m the trial fell to **325 / 83 / 25 / 0 / 0**. Here the reference is the same scene with only the sheet muted. No size jump at the old cutoff; the ultra-thin final geometry is already subpixel before removal. [All samples](data/ranges.json).

## Cost

**One fleet sheet.** When previously idle, the sheet wakes for one extra Flight draw total. With near damage already visible the 12-ship test adds **zero draws**, 240 triangles for ten more visible streams. Each distant leak adds 48 streamed vertices (960 B position+UV), 24 triangles, vs 96 triangles for the raised-range jet. One persistent 12-ID scratch array (48 B payload per batch); same 12-site / 1,152-quad reservation. The crossover can momentarily cost eight more quads on the primary, at most 96 quads including weak warning + late weave. Enlarged HDRP batch bounds cover interpolation and hull offset. No promise of zero cold-start cost: the pre-existing lazy Flight sheet can now be created farther away. Raw sheet capacity is unchanged (92,160 B position + UV, 13,824 B indices, 262,144 B RGBA atlas = 359.5 KiB before driver or object overhead, not a measured memory delta).

Chrome 159.0.8154.113, ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11), WebGL2, 1280×720 DPR 1. Time is for the held scene and post plus BreachFX composition, **not** the full game loop or an FPS claim. Single = real 347 m keel shot. Mixed = 12-ship rendering fixture with one near and ten distant copies/contacts, not a battle simulation.

| Case | Draws | Tris | Compose µs p50 | GPU ms p50 | GPU ms p95 | 8× paired Δ ms | 8× A/A Δ | 8× A/A abs p95 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| High-single | 33 → 34 | +24 | 0.00 → 1.55 | 0.138 → 0.140 | 0.236 → 0.221 | +0.003 | +0.050 | 0.435 |
| High-mixed | 320 → 320 | +240 | 10.30 → 27.05 | 0.678 → 0.647 | 1.012 → 1.357 | +0.051 | +0.116 | 0.625 |
| Lean-single | 27 → 28 | +24 | 0.05 → 2.10 | 0.355 → 0.352 | 1.078 → 1.753 | +0.037 | +0.052 | 0.307 |
| Lean-mixed | 314 → 314 | +240 | 11.45 → 35.50 | 1.422 → 1.346 | 2.408 → 2.562 | +0.017 | +0.018 | 0.162 |

40 interleaved AB/BA pairs per case and matching A/A controls, then 24 pairs of eight-frame blocks for less scheduling noise. Each arm has independent TAA/motion history and identical phase. `EXT_disjoint_timer_query_webgl2`, no readback in timings; 512 valid paired queries, 0 disjoint pairs rejected. Block numbers are per-frame medians of paired differences, not differences of medians. Single-frame tails and A/A spread are noisy; a printed 0.00 µs is below timer resolution, not free work; **draw, vertex and upload bounds are firmer than small GPU deltas**. CPU-only composition: median of 16 × 1,000 calls per arm after warm-up, no GPU submission. Full paired samples, CPU submit measurements and percentiles: [raw](data/webgl.json), [summary](data/results.json).

Managed .NET stress: 12 hulls / 121 wounds, 5,000 warmed composes, **1.429 → 48.224 µs** each, **0 B** managed allocations measured in either loop, 132 trial quads. This is managed, unbound pose math, not a native Unity GPU or frame timing.

## Lifecycle and parity

- Real game orders and world ticks: open through tick 621, sealed at 622 while skin damage remains, plating restored at 1189. A zero-pressure still-open hole at 1958 stops before suffocation. Split, relaunch with a new ID, in-range re-entry of the clean hull, and actual fore-sail shots on all four designs yielded zero trial quads. Tests include mode, skin, pressure, view, dock, missing fleet, transfer and distance controls. Matched renders of the seal and vacuum had no clear trial deltas. No extension of nearby low-pressure warnings to long range.
- **20** observed rig replacements on four designs. The test combines two genuine hit locations, varies the LOD range argument independently of vent range, eases a 10 m packet change and checks the jet before scene traversal. Maximum socket error **0.052 mm** against independently transformed packet contact. Live panels at 111 m: 2868, 2524, 1846, 7532 displaced vertices per design, same on return. Vent submission changed neither live vertex arrays, spar matrix nor tear anchor. Full cull and re-entry replaced the root and mark. No deformation is forced on inactive far cloth.
- Fresh managed and Flight tapes: 23 matched world/UI/hand poses, 576 active vertices, max reflected XYZ error 0.244 mm, UV error 0. 480 stock/trial near or local geometry comparisons matched exactly. See [geometry and fade sweeps](data/geometry.json), [actual packet tape with managed vertices](data/tape.jsonl.gz), [managed log](data/trial-test.log), [Flight checks](data/node.log).
- 1200 held frames reused vertex storage; 60 × 1/60 s and 10 × 0.1 s arrived at identical geometry. Across 6 double-reset cycles geometry, material and atlas each disposed once per cycle. Empty-stage counts settled at 277 geometries / 54 textures / 55 programs (shared caches remain). Native retention still belongs to StageKit. No Editor or native player was launched; **both full Unity trees compiled with local references**, but native HDRP appearance, runtime disposal and performance still need a licensed visual pass.

## Provenance and integration

Live targets and read-only 04.4 developer tree passed `git apply --no-index --check`; applied and reverse-checked only inside disposable private copies. [Sources](data/sources.json): 92/101 captured inputs matched live at preparation, 64 C# sources also matched the Unity archive, 39 local Flight archive art files verified during browser interception. Chrome ran offline with no server. This exercises the staged source with staged assets, **not** a patched distribution. Seeded setup, same held `Ocean` scene, real cameras, identical 8 × 1/60 s history after reset per arm, ending at t = 0.37 s. Main comparisons are direct canvas readbacks; full examples include actual scope paint, not the HTML HUD.

**Additional integration check:** [read-only snapshot](data/compat.json) with 11 changed or additional inputs relative to 04.4, including ship rigs and lighting. Both private Unity copies compiled with zero warnings/errors. Using the same staged assets and tape, 26 more WebGL comparisons and 20 rig replacements passed. The seven gun views again improved on both tiers: High 786 → 2000; Lean 431 → 963. A/A over this snapshot differed in 3 pixels total, peak 1/255 (none met the 24-level threshold). This was a compatibility replay, **not** a remeasurement of performance. Recheck if the tree changes.

Patch SHA-256: `46351a080a9e5681ac179a76cac936feacd64f25dd777e1f0a8df154a8c7b16e`. Only `Playtest/src/breach-fx.js` and `Unity/Assets/Scripts/Client/BreachFX.cs`. Check against the integration tree before applying; do not modify the staged packages.
