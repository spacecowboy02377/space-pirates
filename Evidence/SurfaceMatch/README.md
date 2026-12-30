# 88 · Which way is up on a shared finish?

**No recurring HDRP mask swap or inverted native green channel found. The reproducible fault is in Flight's application of shared finishes to GLBs.** `flight.diff` is a tested proposal, not an applied change. No changes to the game, UV exports, artwork or importer are needed for the test.

## Result

The same 3,864 triangle locations in 322 batches were sampled with the live loader and with only `Playtest/src/assets.js` redirected to the privately patched module. `--live` fails; the trial passes. The six 1024² masks yielded **0 channel errors in 6,291,456 pixels** under straight RGBA input to the real `packed()` loop. This checks packing, not a browser's optional premultiplication round-trip.

| Sample set | Locations | Green reversed, live → trial¹ | Wrong image row, live → trial |
|---|---:|---:|---:|
| Near fleet, non-cloth incl. hull | 1,812 | 1,197 → 0 | 0 → 0 |
| Near sails | 240 | 197 → 0 | 0 → 0 |
| Near flags | 48 | 40 → 0 | 0 → 0 |
| Far non-cloth | 492 | 290 → 0 | 0 → 0 |
| Far sails | 240 | 196 → 0 | 0 → 0 |
| Far flags | 48 | 44 → 0 | 0 → 0 |
| Crew, Officer, Captain | 360 | 204 → 0 | 360 → 0 |
| Port, Market | 312 | 160 → 0 | 312 → 0 |
| Cabin, deck, repair robot (same-UV control) | 312 | 0 → 0 | 0 → 0 |

¹ Common, non-flat, well-conditioned witnesses only. Each of the **2,328 eligible GLB points** was reversed before and correct after. All 194 eligible fittings were already correct. The wrong-row count uses *all* locations, threshold 0.01 texel, accounting for repeat/clamp. Switching Harbor rows changes which texels have enough green signal. `report.json` gives each run's independent counts and the paired intersection, not a subtraction of unlike populations. No red-axis reversal was found on those witnesses. Samples are stratified by batch, **not** area-weighted or a visible-pixel estimate.

## Why change the loader, not the art?

* **Independent reference:** the Observatory relief height recipes were run in memory, not saved. Across all six real normal PNGs, `Nx/Nz` correlates with negative column derivative and `Ny/Nz` with positive row derivative (minimum correlation 0.9844). Rows increase downward, so positive green on this family of maps means **toward decreasing image row**. See `Art/Observatory/materials.py:214–232`.
* **Fleet:** sampled SCF2 and GLB corners match after X reflection, winding reversal and `V' = 1 − V`, including reflected tangent X and unchanged `w` of both signs (`Art/Shipyard/exchange.py:72–77`). Thus the explicit Three bitangent points **down** the file. `Shipyard.finish` installs a +Y shared normal with positive scale. Invert only its Y gain; keep the exported UVs, embedded paint, geometry and tangent handedness. Median mirrored normal discrepancy at equal gain went from **3.195° to 0.0385°** for near non-cloth and **4.571° to 0.0232°** for sails. Equal gain isolates direction: actual gains remain different (native 1, Flight 0.35 cloth / 0.62 other). At actual gain the medians were 4.380° → 1.159° and 12.678° → 8.545°. Not an assertion of identical normals, shading or appearance.
* **Harbor:** the HBR1 and GLB buffers have the same numeric positions, winding, normals and UVs (`Art/Harbor/forge.py:163–169`). These assets do **not** have the fleet's V conversion. The same `flipY=false` identity view therefore sampled the opposite PNG row in all 360 crew and 312 station samples. Reuse the existing repeat-only fitting view (`−V ≡ 1−V mod 1`) for the three shared maps. Its negative Y gain compensates the reversed derivative bitangent. Flipping green alone would leave color and mask on the wrong row. A global texture flip would break fleet registration. No extra image clone or upload setting is introduced.
* **Interiors:** `StageKit.Surface` and `Shipyard.interior` agree on the layout inputs for 1,841 parts. Same-UV controls isolate decoding from geometry. Separately, `primitives.csv` compares 312 unit-local surface points to the *installed Win64 player* cube/cylinder UVs and signed tangents, before native mesh merging. Under X reflection, 127/153 sampled box points and 0/159 cylinder points share a chart coordinate within 0.01 texel. The cylinders differ in tessellation and UV layout. Correspondence uses equal axial height and a radial ray on the sides; cap and box points use their planar coordinates. Both meshes' signed axes follow their own image charts. This is **not** a reason to change packing or flip all normals. The installed 2022.3.57f1 editor's player resource header itself reports 2022.3.54f1; file hash and mesh IDs are recorded.

## Four decoded examples

File-space UV after repeat, mip-zero bilinear. `MAS` is **metal, ambient occlusion, perceptual smoothness**; Flight S here is `1 − roughnessFactor` before the physical roughness floor. Triangles are zero-based in the named batch. All values below are rounded.

| Sample | Native file UV | Native mask RGBA | HDRP MAS | Flight MAS, live → trial |
|---|---|---|---|---|
| 24 `Hull_iron` #157 | .73958, .24974 | 1, .95330, .89392, .54163 | .680, .95330, .49998 | .680, .97899, .66631 → same |
| 02 `Curtain_WingForePort` #442 | .78333, .79687 | 0, .87993, .76026, .16301 | 0, .87993, .23868 | .115, .94597, .25005 → same |
| `Crew_7` #326 | .94227, .68390 | 0, .76875, .64666, .10052 | 0, .76875, .20418 | .160, .90241, .20680 → .160, .89594, .16888 |
| Cabin wood plank, batch 1 #31 | .75000, .68750 | 0, .78627, .81471, .25588 | 0, .78627, .25700 | .065, .90382, .25588 → same |

On `Hull_iron` the image taps at columns 756/757 and rows 255/256 produced ORM `(.95330, .45837, 1)`. Both loaders sampled normal RGB `(.51101, .36566, .97461)`. Only Flight's gain changed `(.62, .62) → (.62, −.62)`; its green-axis cosine changed `−.9999995 → +.9999995`. Crew previously sampled V .31610 instead of .68390. Its linear base RGB changed from `(.00287,.07131,.09501)` to `(.00271,.06732,.08968)`, matching the native reference. For this sample the green-axis cosine changed from −.98499 to +.98499.

## What the material values mean

* `Unity/Assets/Editor/SurfaceImporter.cs:61–91`, `RenderAssets.cs:55–58`, `Scripts/Rendering/Finish.cs:46–88` (under Unity/Assets): linear project contract, sRGB base BC7, linear +Y normal BC5 with no green flip, linear RGBA mask BC7 with input alpha and no coverage rescale. Embedded SCF2 paint uses runtime sRGB PNGs with clamp; normal/mask continue repeating. The probe matched 22 distinct embedded paint hashes and included 1,471 UVs outside the unit square. Three's refreshed UV0 transforms, repeat/clamp and color spaces were checked on each batch. Decode RGB before filtering; do not transfer mask, normal or alpha through sRGB. Maximum trial tint discrepancy was below 6.3e−8; linear tinted albedo at registered chart samples differed by at most 5.58e−6. These figures are for uncompressed source data.
* **HDRP Lit:** `M = R × m`, `AO = G`, `S = lerp(0.5s, min(1.5s,1), A)`. B is the detail mask, not gloss. No detail texture here. Upper clamping means alpha .5 does not always recover `s` at high smoothness. BC5-style decoding uses XY and reconstructs the slope from Z, not the PNG blue byte.
* **Flight:** `Playtest/src/assets.js:20–24,47–88` maps `(G, 1−A, R, 1)`. Metal uses `m × R` only above the .2 threshold; otherwise `m` alone. Indirect diffuse AO uses `1 + .45(G−1)`. Roughness is `clamp(1.4 × incoming, .4, 1) × (1−A)` before Three's `max(.0525, roughness)` and view-dependent geometric term. Flight's flat-surface gloss is recorded separately. Three uses all three normal bytes. Fitting sliders also differ between clients. These response curves explain differing values **without a packing error**. The trial does not retune them. Emissive uniforms are recorded for context, not a native exposure or emitted-radiance measurement; fitting glow is applied at different stages.

## Reproduce and inspect

From `D:/space pirates` on this Windows installation (Python + NumPy/Pillow and Observatory's existing dependencies, Node 20 + installed Three r174, .NET 8 refs, installed Unity managed references, cached HDRP 14.0.11 assemblies, D3DCompiler 47):

```sh
python -B Tests/SurfaceMatch/check.py --live  # fails on the unmodified loader; no report write
python -B Tests/SurfaceMatch/check.py         # require red, apply flight.diff privately, require green
```

The paired job checks SHA-256 of all 26 approved originals, verifies 38 project inputs against the local Stage-M Flight distribution and its manifest, and checks inputs again before publishing. This verifies input identity, **not** that the archived JS bundle was executed. Only an ephemeral child of `Evidence/SurfaceMatch` receives compiler products and extracted paints. Node redirects one ESM URL for the trial. No host, Unity launch, browser, WebGL, network, external tools for patching, saves or asset generation.

* `report.json`: before/after aggregation, importer output, pose counts, per-family pixel tests, height correlations, evidence and input hashes. `traces.csv.gz`: all paired locations; space-separated numeric vectors, native `uv` and Flight `flightUV` before sampling, `*ImageUV` for normal, separate Flight base/ORM coordinates. Primitive controls are same-UV here, not matched positions. `primitives.csv` is the separate unit-local comparison.
* `witnesses.json`: real RGBA8 source texels and bilinear weights in row-major order (the `orm` source taps are the original Unity RGBA), live/trial uniforms, bases, sampled values, folded outputs. FXC constant-folds installed HDRP `LitDataIndividualLayer` + Core sampling, normal unpack, `SRGBToLinear` on all four base taps, and the installed Three chunks adapted from GLSL syntax to HLSL with texture lookups supplied as constants. `hdrp` outputs: `[M,AO,S,R]`, `[normal.xyz,G]`, `[UV.xy,B,1]`; `three`: `[M,AO,S,R]`, `[normal.xyz,G]`, `[bitangent.xyz,B]`, `[flat gloss,diffuse after metal.rgb]`. The RGB components in the first three outputs are linear tinted albedo. Numeric tolerance 5e−6. This is a shader arithmetic cross-check, not a renderer.
* `existing.txt`: the 13 Rendering Python tests and three FinishFix CPU tests (live and trial) pass. Rendering already checks asset validity, managed import contracts and shader compilability/bindings. FinishFix covers sharing, upload keys, fitting transforms relative to the previous loader and authored map preservation. It calls `finish` directly for synthetic GLB materials. Neither suite compares signed response to the authored height and file rows through real `Shipyard.load`. No duplicate browser or rendering suite was added.

### Limits of this evidence

Player/Editor builds type-check unmodified client sources. Managed `SurfaceImporter.Configure`/`Matches` run on real UnityEditor settings. A separate .NET recorder runs the readers, `Finish.Get`, and fitting surface factory against recording substitutes for engine-only APIs (including material property writes and validation submission). Native material validation, `Color.linear`, actual import/transcoding, `CombineMeshes` and `RecalculateTangents` are **not executed**. Transfer uses the linear-project contract. Fleet uses its supplied tangents; Harbor and same-UV fitting native frames are analytic per-face references. Three's derivative basis uses front-facing local edges and transformed UVs before wrap; an X-reflected winding is checked too. All three high-detail PoseBank skins retain their material references, indices, positions, normals and UVs across 49,780 bind vertices. No animated lighting or cloth backface behavior is inferred.

Sampling selects up to twelve evenly distributed triangles per batch at native barycentric weights `(.25,.4375,.3125)`, swapping the last two for exported fleet winding. A sign witness requires face alignment >.8, both projected axes with absolute cosine >.5 in both bases, and absolute signed source green >.025 in both runs. The comparison does not model browser Canvas rounding, BC compression error, higher mips, anisotropy, exposure, screen derivatives of geometry, post-processing or visual output.
