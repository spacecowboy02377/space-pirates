# OceanGlass • Earth material study

**Decision:** Take the [paired material diff](../../Tests/OceanGlass/OceanGlass.diff) to native review. Also take the separate [direct-canvas rim diff](../../Tests/OceanGlass/LeanRim.diff) if shipping Flight Lean: the material alone does **not** fix that path’s clipping. Flight rendered better in the controlled comparisons. HDRP passed source, compiler and formula checks only; do **not** approve native visuals or ship from those checks alone. Neither diff was applied to the shared game.

**Look first:** [04.4 detailed A/B](Sweep/Detail.png) · [04.4 full views](Sweep/Orbit.png) · [limb, ice, dateline and sunset](Live/Range.png) · [direct vs High](Rim/Comparison.png) · [motion stills](Live/Motion.png). Full-resolution files in `Sweep`, `Live` and `Rim` use A = stock, B = candidate. Plates crop or resize actual captures, without regrading. [Earlier highlight shapes](Iterations.png) show why the very round hot spot and narrow ridge were rejected. The selected reflection is deliberately directional and soft, not animated waves.

## Why it looked washed out

* **Flight, High:** [orrery.js](../../Playtest/src/orrery.js) uses one `.64` roughness, `.035` metalness, and a blue glancing-angle term after scaling the lit material by `.77`. This sits underneath a separate cloud shell and additive haze. On clear, off-centre Pacific water the extra blue term supplied **0.04437 of 0.07705** mean scene-linear surface luminance (57.58%); in the reflection core, specular alone supplied 60.15%. Neither stock nor candidate hit 255 in any sampled High globe channel. A broad blue veil and a poorly distinguished sun reflection can look overexposed even without clipping. Reducing global light or exposure would miss this distinction.
* **Flight, Lean:** the additive haze goes through tone mapping and sRGB conversion **before** addition on the direct canvas. Hiding only that shell in a diagnostic rerender reduced Pacific and Baja clipping to zero in both arms. See the [haze isolation](Haze/Ablation.png) and [numbers](Haze/ablation.json); those hidden-shell images are not proposals.
* **HDRP:** [OrbitalStage.Body](../../Unity/Assets/Scripts/Client/OrbitalStage.cs) clones [Finish’s rock material](../../Unity/Assets/Scripts/Rendering/Finish.cs). The `.36` gloss request feeds the `.18–.54` smoothness remap of `rock_M` alpha. The texture actually yields `.196 / .289 / .372` minimum/median/maximum smoothness, uncorrelated with shorelines. Night is multiplied by `.45` at zero exposure weight, with no solar fade, unlike Flight’s `.72` and `1−smoothstep(−.26,.22,N·L)`. These are source findings, not a diagnosis from a native screenshot.

## Paired change

* Use **the already-filtered linear Earth and ungated Night samples**. Low red, blue exceeding green, restrained green and no city signal give a soft wet weight. Mixed/coastal texels lose reflectivity first. No classification texture, extra sampler, runtime map processing, UV offsets or time/noise input. See [exact GLSL recipe](../../Tests/OceanGlass/recipe.py), [HDRP adapter](../../Tests/OceanGlass/OceanGlass.shader) and [full map audit](Live/maps.json).
* For view toward the camera `V`, surface normal `N` and existing sunward `L`, form `m = dot(reflect(-V,N),L)` and `a = dot(V,cross(L,N))`. The footprint `1/(1 + 16 max(0, 1−m + 7a²))` narrows across the sun, broadens toward normal incidence, and fades at grazing/low sun. The square is invariant under the clients’ X reflection. Interpolate from the stock night finish to **.77 land** or **.66 water down to .41 at the wet mirror**. The existing lit BRDF makes the glint; no extra emissive spot. This is an artistic, view-dependent effective roughness, not a calibrated ocean BRDF. Other lights still see that roughness within the footprint.
* Flight keeps its night gate, and reduces only the duplicate **surface** blue term by up to 55% in daylight. HDRP wraps Lit’s `GetSurfaceAndBuiltinData`, retains the inherited tangent normal, metal and AO, adjusts smoothness, and applies Flight’s fade to city emission once. It undoes inverse exposure **only for the city classifier**. Do not stack another city gate. The geometry normal controls the footprint; the normal map still participates in Lit lighting.
* The Earth clone alone opts out of receiving SSR before Lit validation. Stock rock never reached [the .39 cutoff](../../Unity/Assets/Scripts/Rendering/LightRig.cs); the new mirror would. This is intended to avoid adding globe ray marches, not to change ship SSR. Keep `DepthOnly`, `MotionVectors` and **`ShadowCaster`**: the live shadows-only eclipse disc shares Earth’s material. Missing/unsupported shader, missing required pass, or non-D3D11 device retains the validated stock material. Target is the project’s **D3D11 deferred** configuration, not a general forward/XR shader.
* No changes to the panorama, stars, key/rim/ambient lighting, exposure, Earthshine code, ship materials, radii, poses, frame clocks, cloud shell, night texture or other art. The optional Flight-only rim patch is separate and was tested **on top of** the material diff. It attenuates only the daytime direct-canvas contribution after encoding, guarded by `TONE_MAPPING` in Three r174. The fade starts at `.232` just inside the globe tangent `sqrt(1−(965/992)²) = .23172` and ends at `.28`. It is a tuned approximation, not linear compositing; recheck after any renderer, exposure or shell-radius change.

## Matched WebGL results

[Verified summary](Live/verified.json) · [per-view inputs and measurements](Live/views.json) · [direct summary](Rim/verified.json) · [direct views](Rim/views.json) · [control](AA/views.json). Display luma here is `.2126R + .7152G + .0722B` on **0–255 output codes**, not linear light. `clip` means any channel equals 255, not that the whole pixel is white.

| High region | Samples | Stock Y′ | Material Y′ |
|---|---:|---:|---:|
| Pacific, clear mirror | 1,813 | 119.25 | 193.86 |
| Pacific, clear outer water | 152,618 | 76.77 | 64.22 |
| Baja, clear mirror / water | 1,251 | 124.48 | 190.18 |
| Baja, same footprint / land | 466 | 147.58 | 122.29 |
| Desert, dry mirror | 1,832 | 157.19 | 132.81 |
| Overcast, mirror below cloud | 760 | 205.19 | 213.32 |
| Cities, dark-side lights | 41,311 | 82.57 | 82.57 |

Baja absolute separation grew **23.10 → 67.88** and the bright side moved from land to water. This is a visible change in finish: inland ground loses some brightness, not just the ocean gaining a highlight. Overcast retained 38.89% of the surface’s linear change with mean coverage `.771`, consistent with the existing `.79` opacity shell. No cloud coverage is applied twice. The High Cities frame was identical in scene, resolved, velocity, bloom and display readbacks. The 104,790 near-depth launch pixels (`z < 130`) had no change in raw scene RGB. High depth, motion vectors and raw sky RGB (`z > 9500`) matched across all cases. No extra calls or triangles.

**Classifier evidence.** [maps.py](../../Tests/OceanGlass/maps.py) checks all 8,388,608 texels against the [Observatory coastline convention](../../Art/Observatory/planets.py) used when making Night (`R ≤ 15, G ≤ 84, B ≥ 45` in bytes). 5,350,655 strong wet texels (`weight > .5`), 98.85% of proxy water; zero positive weights on 2,975,510 proxy dry texels or city red ≥4. Zero strong wet on 1,971,404 high-confidence dry interior samples from the separately resampled, checksum-verified local 21600×10800 Blue Marble source. The latter excludes the repaired NE fill area and ambiguous coast. Weighted strong wet area 68.99%; mean first-to-last column step .00287, maximum .883, constant poles. These are palette checks, **not** geographic truth: dark lakes may glint, shallow water can stay matte, and filtering, mip levels and BC7 can shift a shore.

[Diagnostic passes](../../Tests/OceanGlass/sample.mjs) read the real filtered base/night, angles, material roughness, lighting terms and independently posed cloud alpha after each matched capture. Clear = alpha < .08, cloudy > .70; day `N·L > .26`, mirror `m ≥ .997`, outer `.4 < m < .91` and `N·V > .28`. A separate filtered coast test leaves a gap for mixed pixels. Across 4,959,718 High globe samples (not unique locations), **103,207 / 103,207** daytime samples below `.55` roughness were judged water, **zero** in 1,658,130 definite dry samples. No isolated surface-luma deviation above `.0005` in 907,793 dark-side samples (`N·L < −.26`). [Baja mask](Live/Baja-mask.png): blue water, brown dry, grey uncertain, pale yellow mirror over water, pink other mirror; [delta](Live/Baja-delta.png) is amplified 5×, coral brighter/cyan darker, not a beauty frame.

| Lean globe clipped | Stock | Material only | Material + rim |
|---|---:|---:|---:|
| Pacific | 28.77% | 22.86% | **3.75%** |
| Baja | 30.68% | 25.91% | **4.01%** |
| Cities | 0.052% | 0.052% | 0.052% |

Both patches together reduced mean absolute interior RGB error against the High candidate, Pacific `30.86 → 23.36 → 13.34`, Baja `29.23 → 23.78 → 15.05` codes. All ten non-night diagnostic views ended below 35% of their stock clip fraction. **Not eliminated:** a narrow bright limb remains, and the grazing mirror still clips 63/954 pixels. The optional correction left **all 12 High A/B pairs** byte-identical to material-only. Direct MSAA shows small repeat noise: Cities had 20 mismatched channel bytes vs 11 stock-repeat (17 vs 6 with the rim). Across the 12 direct views, five pixels more than 4 m outside the analytically projected sphere varied by over four codes; no claim of byte-identical direct sky.

## Motion and cost

[Pan](Live/pan.webp) · [moving coast](Live/coast.webp) · [dry inland](Live/inland.webp) · [High tracks](Live/motion.json) · [direct tracks](Rim/motion.json). Lossless 1:1 crops, left A/right B, 48 frames at nominal 60 Hz each; loop end is a **cut**. Six matched High sequences (held, spin, pan, orbit, coast, inland) and three Lean sequences (pan, coast, inland), 30 Hz globe steps except held. The positive display-difference centroid above 30 codes moved 31.47 px High / 30.94 px Lean on a pan vs a separate geometric reflection solution of 30.88 px. Maximum held step .80 px. The centroid can be biased by up to 8.80 px by projection, asymmetric lighting, cloud or shore; it is not the analytic peak. Neither moving inland sample produced a positive highlight. Worst frame-mean absolute second difference of the High A/B luma delta at Baja was 1.88 codes, worst per-frame p99 22.91; the moving shore is the highest-variation case. These are short controlled sequences, not a full orbital endurance test. [WebGL loss/restore](Live/recovery.json) rebuilt the PMREM and reproduced the warmed candidate exactly after resetting history without resizing; resize-after-restore was not validated.

Chrome 159, WebGL2 ANGLE/D3D11 RTX 3080, 1280×720, warmup, alternating AB/BA `EXT_disjoint_timer_query_webgl2`, one arm per animation frame, no image readback in timing windows. A/A = paired stock control. [Raw timing](Live/timing.json), [repeat windows](Cost/), [direct timing](Rim/timing.json). Times are **paired B−A**, milliseconds per draw, not the difference of independent medians.

| Mode | A/B pairs | A/A median | A/B median | A/B p95 |
|---|---:|---:|---:|---:|
| Isolated Earth, four draws/query normalized | 192 | 0 | +.003584 | +.004608 |
| Orrery + High post | 384 | +.001024 | +.005120 | +.395264 |
| Orrery + Lean, material only | 192 | 0 | +.006144 | +.830464 |
| Orrery + Lean, material + rim, separate run | 288 | +.001024 | +.004096 | +.315392 |

Isolated median time `.03994 → .04365 ms` (+9.3%). Absolute cost was small here, but full-path tails were noisy; one Lean window’s paired median was +.228 ms. The separate rim run does not demonstrate a speedup. These are not whole-game FPS, low-end GPU or native timings.

## Provenance, native gate and rerun

* [Sweep](Sweep/receipt.json): rebuilt `flight.js` SHA-256 matched the 04.4 Flight ZIP exactly (`ad685226…`). Captures use the real source modules in an instrumented scene, **not** a screenshot of the retail executable. [Live](Live/receipt.json) (`c854861c…`) followed concurrent eclipse changes. The earlier combined patch hash in Sweep predates native guards; **the patched Flight module is identical** (`bc310acf…`), and all 12 High comparisons including launch match by hash. [Rim](Rim/receipt.json) (`36c58e8e…`) followed a further `ships.js` change; relevant globe/lighting modules matched, and High hashes still matched. Keep these receipts separate. Early iterations retain selected crops/source PNGs and measurements only; use `Live` for the final checks.
* [Fixture](../../Tests/OceanGlass/lab.mjs): locally installed Chrome on a pipe, ephemeral private directories, offline context and intercepted allowlist, no listener or web fetch. [Asset check](../../Tests/OceanGlass/fixture.py) pins both ZIPs and all 39 requested assets, with surface bytes checked across both clients and local art. Actual `Ocean.prepare`, PMREM, Orrery and Optics; same camera/pose, independent eight-draw High histories, matched last jitter. [Camera cases](../../Tests/OceanGlass/views.mjs) comprise a recorded free launch at frame 0 from `Evidence/Reembark/stock/views.tsv.gz` plus eleven diagnostic orbital views with controlled Moon packet, no fleet or port. Mirror poses are selected to expose the effect, not a claim about gameplay frequency. No saves or existing browser profile used.
* [Native report](Live/unity.json): `git apply --check` and actual application **only to scratch copies**. Roslyn compiled all 64 runtime scripts under editor and standalone definitions on 04.4 and live copies with warnings as errors. Installed HDRP 14.0.11 headers + D3DCompiler produced four GBuffer VS/PS pairs and the referenced Lit DepthOnly, MotionVectors and ShadowCaster pairs. Those three Lit pairs were byte-identical with and without `_DISABLE_SSR` in the tested variants. Default fragment sample instructions stayed at 8; approximate instruction slots grew **225 → 290**. [27 float probes](Live/probes.json) compare the actual Flight shader snippet with constant-folded HLSL roughness and night factors, including both sun axes and reflected coordinates. Max absolute difference `7.36e−7` rounded up. This is formula agreement, **not HDRP rendering**.
* **Native approval still required:** import and retain the resource and `UsePass` variants, verify GBuffer/stencil and texture scale/bindings, BC7/mip coastlines, clouds (HDRP alpha cutout differs from Flight), day/night transition, default and fallback sun, depth/motion/TAA, shadow-only eclipse disc, SSR exclusion and GPU frame cost in a D3D11 deferred player. Verify fallback before considering any additional rendering mode. No Unity process ran here. No shared shader, source, texture, package or build was written.

From `D:/space pirates` in Git Bash, using existing project dependencies, Node, Python with Pillow/NumPy, Chrome and the existing offline compiler references. The first two commands recheck saved results. Use **fresh labels** for a new capture; keep the game sources still across runs. Omit `--live` to require a byte-exact 04.4 full build. The validator intentionally fails if the pinned Earth module, baseline, assets, renderer or expected image hashes drift; inspect differences instead of replacing goldens.

```bash
node Tests/OceanGlass/check.mjs Live AA Haze Cost Sweep
python -B Tests/OceanGlass/direct.py Live Rim

node Tests/OceanGlass/run.mjs AA2 --aa --live
node Tests/OceanGlass/run.mjs Live2 --timed --live
node Tests/OceanGlass/veil.mjs Haze2 --live
node Tests/OceanGlass/bench.mjs Cost2 --live
python -B Tests/OceanGlass/maps.py Live2
python -B Tests/OceanGlass/hdrp.py Live2
node Tests/OceanGlass/check.mjs Live2 AA2 Haze2 Cost2 Sweep
python -B Tests/OceanGlass/review.py Live2
node Tests/OceanGlass/rim.mjs Rim2 --live
python -B Tests/OceanGlass/direct.py Live2 Rim2
python -B Tests/OceanGlass/plates.py Live2 Rim2 Haze2
```

`node Tests/OceanGlass/check.mjs AA` must reject unmodified stock as an improvement. `python -B Tests/OceanGlass/hdrp.py --control` must reject a constant wet-mirror control; that is a numeric negative control, not a native screenshot. [paired.py](../../Tests/OceanGlass/paired.py) regenerates only the two private diffs from the pinned material source, original 04.4 Unity script, recipe and adapter. Do not regenerate against a changed material without rebaselining. Final SHA-256: `OceanGlass.diff` `1f1043481cda5228b8b991ec115a9485103c664282cff9bcd48267d422157655`; `LeanRim.diff` `7e00d527fd542199b4828ec45729f222ef48449e54c6558ca7233c38af02fe28`.

## Imagery and credits

Retain [Observatory provenance and numbered sources](../../Art/Observatory/README.md), [input checksums](../../Art/Observatory/inputs.json), [citations](../../Art/Observatory/citations.json) and [game notices](../../Docs/Notices.txt). Earth imagery adapted from NASA Earth Observatory / NASA GSFC, Blue Marble: Next Generation, August 2004, topography and bathymetry (Reto Stöckli) [1,7,9]; clouds from Blue Marble 2002 (Reto Stöckli, enhancements Robert Simmon) [3,8,10]; Black Marble 2016 (Miguel Román, Joshua Stevens; Suomi NPP VIIRS) [2,6]. Moon adapted from NASA Scientific Visualization Studio’s CGI Moon Kit (Ernie Wright, Noah Petro; LRO/LROC WAC team at ASU and LOLA) [4]. Historical adaptations, not simultaneous observations or current weather. No NASA endorsement implied [5]. No new source imagery was obtained.
