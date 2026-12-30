# Stern glass — private result

**Keep the three emission colors only.** [Two loader hunks](stern-glass.diff) · [Low sun, intact and broken](Glass.png) · [Close quarter](Transom.png) · [Launch and reverse](Launch.png) · [Checksums and costs](receipt.json). These are private comparisons, not edits to the shared client source, player builds or art. Use only the two additions in the diff, not whole-file replacement from the frozen snapshot.

The supplied PortProof helm frames, locked stern/profile references and fitted plates/castings suggested preserving 02's blue arches, 05's small turquoise gallery and 10's ember panes against the brass. The warm 24 already reads well. Its window material is also shared by bow/hull details. All 26 approved art checksums matched. No rebake.

## Results

Flight High, 1920 × 1080, measured local key altitude +5.659126°. These are display Y′ values (0–255, `0.2126 R + 0.7152 G + 0.0722 B` on sRGB bytes), not light intensities. Values are before → after. Separation is median pane Y′ minus median Y′ in a 2–3 pixel ring outside visible glass. It is a local contrast proxy, not a measurement of a particular trim material. Paired gain is the median of pixel differences, not the difference of medians.

| Fit | Core pixels, helm | Helm Y′ | Paired gain | Helm separation | Broken Y′ | Broken separation |
|---|---:|---:|---:|---:|---:|---:|
| 02 Keelwing | 4,512 | 57.1060 → 86.8528 | +29.8872 | 15.9262 → 45.4592 | 57.2464 → 86.5560 | 13.4430 → 42.5142 |
| 05 Silk Knife | 1,990 | 100.9452 → 130.4464 | +29.5544 | 83.7510 → 113.1714 | 100.2300 → 129.0816 | 80.5894 → 109.3126 |
| 10 Shearwater | 2,049 | 23.7350 → 62.6650 | +39.2870 | 6.6302 → 45.4314 | 25.5946 → 62.8816 | 12.2588 → 49.2610 |
| 24 Secondhand Ghost | 1,808 | 172.2550 → 172.2550 | 0 | 156.7522 unchanged | 165.7656 unchanged | 143.9300 unchanged |

All 20 pairs passed. 24's five full-frame PNGs were byte-identical before/after. Across 105,930 fully covered glass samples in the 15 modified frames, no channel reached 254 (peak 252). Maximum frame-mean increase was 0.561667 Y′. Beyond 3 pixels of any glass coverage, per-channel change was at most 2; beyond 7 pixels at most 1. The galleries retain dark dividers, and the separated stern stays readable. At 10's close quarter the panes reach 68.5 against a mixed trim ring of 70.2: the brass ribs still catch brighter highlights than the glass. There is no claim the glass outshines every surround.

[Full frames](Proof/) use `{02,05,10,24}-{launch,low,broken,quarter,reverse}-{before,after}.png`. For example: 10 [helm before](Proof/10-low-before.png) / [after](Proof/10-low-after.png) and [split before](Proof/10-broken-before.png) / [after](Proof/10-broken-after.png). The three sheets are ungraded 1:1 crops. The separate `-mask.png` files encode 0–8 samples, not display previews. [All metrics](Proof/contrast.json) · [Original](Proof/before.json) · [Candidate](Proof/after.json).

## What changed, and what did not

| Fit | Existing sRGB emission | Candidate sRGB emission | Near glass triangles |
|---|---|---|---:|
| 02 | .15, .25, .38 | .20, .35, .51 | 536 |
| 05 | .09, .44, .50 | .24, .51, .555 | 2,716 |
| 10 | .23, .11, .055 | .43, .235, .115 | 736 |

- Flight: during loading, require near model identity, `Stern_window`, `window`, glass finish, nonzero color and positive power. Set emissive RGB in explicit sRGB. This includes glazed cupolas in that mesh, not adjacent lamps.
- Native: SCF2 has no material names. Match `glass`, slot 5, the exact near `Fleet/NN` path and existing authored RGB signature before finish interning; changed or unlit signatures fall through. Existing `Finish` performs linear conversion. Revalidate both selectors if the art is re-exported: Flight matches the named lit material, Native matches the locked values.
- All other material fields stayed unchanged. No geometry, shader, light, sky, exposure, deck, lantern, breakup or LOD policy changes. The far atlases bake the panes into the laminate and were deliberately left alone. These are **near-tier** gains, not a claim about distant contrast or the visual transition to the distant atlas.
- The [managed probe](Proof/managed.json) compiled the actual C# 9 loader and finish against existing local Unity references, then exercised real SCF2 near/far loads with the project's `SurfaceMatch` recording boundary. `Solar.LoaderContract` and `LodLoad` passed on all four fits. Only the three target emissions changed in 315 Flight mesh records and 240 Native batches. Zeroed in-memory panes (including zero intensity with retained color on Flight 05) left all 315/240 records equal. Maximum modeled linear channel difference versus Flight was 3.1789817389604735e-08. **Native validation is managed parameter parity, not an HDRP render**; no Unity Editor, import, license or builds used.

## Render cost

Counts matched before/after for every held view, including points, lines, programs, allocated geometry/texture counters, lights, section transforms, camera/projection, exposure, visible glass masks and local depth hashes. Each view had 3 lights and 40 programs. No new per-frame code, material, mesh, image, light or pass. Source cost: +6 lines / +486 bytes Flight, +10 lines / +624 bytes Native. Minified in-memory Ocean QA bundle +275 bytes, not a packaged build measurement.

| Fit | Helm calls / triangles, either arm | Broken calls / triangles, either arm |
|---|---:|---:|
| 02 | 138 / 499,938 | 173 / 653,884 |
| 05 | 132 / 469,806 | 167 / 623,752 |
| 10 | 188 / 695,352 | 173 / 677,244 |
| 24 | 136 / 541,342 | 171 / 695,288 |

Loaded inventory: Flight 132 materials, 315 geometries, 37 texture sources; Native near+far 240 batches/meshes, 645,296 triangles, 53 materials, 36 maps. These are inventory counts, not per-frame draws or byte-accurate VRAM.

[GPU timer data](Proof/cost.json), milliseconds, Chrome 159.0.8154.113 / RTX 3080 / ANGLE D3D11. Held 10-low, same scene and full post processing via `Optics.draw`, no simulation, UI or readback inside queries. Only the measured emissive values switched on the loaded material. All samples: 188 calls and 695,352 triangles. Balanced run used four separate histories, 96 rows, each arm in each position 24 times with each ordered predecessor represented equally. A/A is stock versus stock. Intervals are 10,000 block bootstrap resamples of 24 complete order quartets.

| Balanced | Before p50 / p95 | After p50 / p95 | Median paired Δ | 95% interval on paired median |
|---|---:|---:|---:|---:|
| A/A | 0.652800 / 6.902784 | 0.603136 / 6.043648 | −0.009728 | [−0.168960, +0.018432] |
| A/B | 0.572416 / 5.901312 | 0.668160 / 6.583296 | −0.005632 | [−0.148480, +0.027136] |

The first five sequential windows (160 pairs each) were order-sensitive: A/A paired median +0.018432 ms (forward −0.582656, reverse +0.635904); A/B +0.339968 (forward +2.115072, reverse −1.264128). Initial A/B marginal p50/p95 was 2.144768/6.423552 → 2.198528/6.553600 ms. The balanced run still has wide tails and a higher candidate marginal p95. **Unchanged work counts are proven; a speedup, exact zero GPU time difference or unchanged tail latency is not.** Raw queries: [initial](Proof/timing.json), [repeat](Proof/timing-repeat.json), [balanced](Proof/timing-balanced.json).

## Test design and rejected trials

- The pre-change [A/A fixture](Red/contrast.json) failed nine visual gates as expected; the managed test also rejected zero changed finishes. [Metal](Metal/contrast.json) .32 → .28 changed no pixels on any of four helm pairs (mask red channel is zero). [Roughness](Reflection/contrast.json) .46 → .42, smoothness .54 → .58, produced zero median gain on 12 pairs; just 43/6/17 pixels shifted in the three target helm frames by at most one byte. Isolated oblique highlights did not improve pane separation. Neither experiment is in the handoff.
- Offline intercepted Chrome loaded the frozen `base/` Ocean sources and local Stage-Release043 Flight assets, with the loader substituted only on the candidate arm. No live server or player profile. Captures use real WebGL 2 framebuffer bytes after eight matched held jitter samples. The separate diagnostic rerenders use a temporary marker on the same visible geometry before temporal filtering; only pixels covered in 8/8 samples enter the core. No marker is present in the comparison frames.
- Recorded `Reembark/stock/views.tsv.gz` launch rows 0/13/43/36, helm orbit `(88,30,72)` at +56.676602°. For low sun all ships' position/forward/velocity rotate rigidly about X by the orbit angle from `StaticSea/Final/lap.csv` tick 811. Sun direction and lighting are unmodified. Close quarter `(25,12,46)` and reverse `(-77,14,57)` use the same low sun. Broken `(76,21,84)` reuses recorded row 54, tick 184, about 5.23 s into separation; only the home fit and common orbit were substituted. This exercises the existing seven-section code, not four independent gameplay kills.

## Replay from project root

`Tests/SternGlass/` contains the harness. The original `base/` is retained to isolate concurrent work. Recheck stored proof with `python -B Tests/SternGlass/measure.py Proof`, `python -B Tests/SternGlass/native.py Proof`, `python -B Tests/SternGlass/cost.py`, `python -B Tests/SternGlass/sheet.py`, then `python -B Tests/SternGlass/handoff.py`. The last command checks hashes and integration context and regenerates only the private diff and receipt. For an independent render without overwriting Proof:

```sh
python -B Tests/SternGlass/variant.py Retest
node Tests/SternGlass/capture.mjs Retest before all
node Tests/SternGlass/capture.mjs Retest after all
node Tests/SternGlass/capture.mjs Retest before dark
node Tests/SternGlass/capture.mjs Retest after dark
python -B Tests/SternGlass/measure.py Retest
python -B Tests/SternGlass/native.py Retest
```

The timer capture command is `node Tests/SternGlass/capture.mjs Retest after bench`, then repeat with `--repeat` and `--balanced`. `cost.py`, `sheet.py` and `handoff.py` target Proof, not Retest. Any integration with the separate cabin lights or breakup work needs a new combined comparison.
