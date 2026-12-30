# SkyRelease · managed sky, exposure and surface verification

**The staged sky, key direction, importer policy and fixed exposure pass. Two parity checks still fail: camera roll near the poles and Flight’s handling of shared GLB finishes.** No recorder, production, import settings or artwork changed.

## Evidence and scope

The authoritative [run ledger](release/runs.json) covers 2026-12-30 00:51:54–00:52:38 AEDT. The [input manifest](release/inputs.json) hashes 309 project inputs including all 63 runtime C# files. Tests ran in a private copy with their normal evidence destinations. Inputs were unchanged during the run; 27 existing evidence files were hash-checked unchanged. `attempts/` contains superseded runs (incomplete isolated dependencies and an earlier source snapshot), not release results. Output paths printed by individual logs refer to the private tree. The reports linked below are the retained copies.

This is an offline check of managed paths, live Flight modules, source assets, shader calculations and software-rendered probes. No Unity Editor or player launch, full project build, actual AssetDatabase import, BC6H sampling, filtered irradiance, shadow map, SSR or final-frame equivalence is claimed. Eight of ten ledger entries returned 0; two returned 1. The suites overlap, so do not add their gate counts.

| Check | Exit | Result |
| --- | ---: | --- |
| [SunMatch](release/SunMatch/report.json) | 0 | 33,514 sky samples, 37 lap samples, 8 folded haze cases. Disk errors at 50/10/1%: 0.00034946° / 0.00040774° / 0.00075014°. Sun and rim axes within 0.0000016° of Flight. |
| [GlobeFit](release/GlobeFit/report.json) | 0 | 25,425 vertices, 4,844 poses, max landmark error 0.00002697°. 29,521 camera cases, min corner clearance 0.180898 m. 32 reflection rays (4 cloud-only); max error 0.00011745°. |
| [StaticSea strict](release/StaticSea/Final/report.json) | 0 | 4,841 poses, **80/80**, rejected 20/20 bad controls. Matched key delta 0.00000713°; alternate helm sun ≤0.03369 px at 1920×1080 over 750 shared ticks. No geometric occultation disagreement. 68 Flight dome taps; 16 haze comparisons within 6.44e−7 linear RGB before postprocessing. |
| [StaticSea strict + pole sweep](release/StaticSea/Final/pole-report.json) | 1 | **84/88** including the standard 80; rejected 20/20 bad controls. Four live failures, no fault injection. |
| [SkyGate](release/SkyGate.log) | 0 | 2/2 selections, 45/45 bad controls rejected. 23 required assets; optional sky registered. 11 stale-setting repairs; four invalid cases rejected by the staged importer/rig harness. |
| [SkyImport source check](release/SkyGate/luminance.json) | 0 | Used current `assets`, `flight_axis` and `luminance` checks with the new staged callback results, not a second full compilation. Max disk errors against each sky’s own key: 0.000753° matched, 0.001210° fallback. Solid-angle mean luminance ratio 1.000081669. |
| [Rendering tests](release/Rendering.log) | 0 | 13/13 passed, including view vs probe exposure. |
| [Shader checks](release/Shaders.log) | 0 | 14 successful D3D11 checks including sky baking/rendering, haze and Lit passes. |
| [Surface assets](release/Surfaces.log) | 0 | Six material triplets, four planetary maps, original panorama; 26.81% cloud coverage at 0.42 cutout. |
| [SurfaceMatch live](release/SurfaceMatch/diagnostic.json) | 1 | 13 GLBs, 322 batches, 3,864 locations. 2,417 reversed green axes and 672 wrong image rows. **0 packing errors in 6,291,456 straight RGBA pixels.** |

## Staged sky and brightness

`SkyFlight.hdr` is present and byte-identical to the reprojected candidate. The original `Sky.hdr` remains required. The optional policy is linear, mipmapped BC6H AutoCubemap with no importer convolution. `RenderChecks` verifies the required original separately from the selected sky, yaw, directional key and haze. There is **no remaining managed registration mismatch**. See [staged selections and rejections](release/SkyGate/report.json).

- Both files or matched-only at runtime: SkyFlight, 0°, Flight-aligned key. Matched-only still fails required-asset validation without the original.
- Missing or unloadable optional file: original at 187.16° with its own low key, **38.26° away from Flight**. A supplied malformed optional asset is not a strict pass. Neither sky: warning, high direct key and no disk.
- HDRP’s matched sun/rim are 72,000/31,819.357 lux; Flight uses 3.1/1.37. Matching their ratio and direction does not establish equal brightness.

[Exposure observations and input hashes](exposure.json) use the linked setup and real managed Core RP `ColorUtils` defaults, not the orientation recorder’s substitute. Both skies use fixed EV100 14, compensation 0, lens attenuation 0.65, exposure 5.086263e−5 and sky multiplier 19,660.8: **net visible sky gain 1**, ACES, bloom 0.12. Flight uses ACES Filmic, sRGB, exposure 1.02, environment intensity 2.35 and hemisphere fill 1.02. Its dome lifts and tints dark values: a neutral 0.001 input gives (0.00355, 0.0038, 0.0041) before tone mapping, versus neutral 0.001 for HDRP’s visible sky. Agreement on haze does not mean agreement on the dome.

Flight’s PMREM input was captured before convolution at 2048×1024 with a per-channel cap of 8. HDRP’s baking path omits camera exposure and saturates at 65,504 after multiplication. At the package defaults, 227 **source RGBE texels** exceed the corresponding 3.331706 threshold in at least one channel. This is not a count of clipped imported cubemap pixels. The clients’ exposure and indirect-light units are not directly interchangeable.

## Remaining live discrepancies

1. **Near-pole roll, not a stale recorder.** [Prior proof](../StaticSea/Final/README.md) and both new strict reports differ in `sourceSHA256` only when comparing corresponding JSON reports. The [archived old-stage report](../StaticSea/report.json) remains separate. The [four failing gates](release/StaticSea.log) use 0.001° basis and 0.1 px sun limits; both eye gates pass at 1 mm. Focus selects different up hints in 23/200 cases around the squared transverse cutoff 0.0001: max 174.435173° and 416.422087 px (`focus/-1/20` for sun). Lookout peaks at 0.337799° and 1.670566 px (`watch/0.002`, 2 mm off-axis at 90 m). Rebuilding from raw inputs before `LookRotation` still gives 416.422060 and 1.150721 px. Inspect `OrbitalStage.cs` and `Playtest/src/stage.js` camera up selection, not the celestial axis or the gameplay `verticalSight` condition. The prior alternate roll probe is diagnostic only.
2. **Flight GLB tangent and UV conventions.** [Original live failure](release/SurfaceMatch.log) was propagated, not converted to success. The diagnostic records the failing run’s metrics without applying the historical trial patch. All 2,417 eligible live GLB green axes were reversed (1,964 near/far fleet, 257 crew, 196 station); 194 eligible fitting controls were correct. No red-axis or managed-side reversals. Crew 360/360 and station 312/312 sampled the wrong row; fleet and same-UV fitting controls did not. `Playtest/src/assets.js` treats all GLBs alike although fleet exports `1−V` and Harbor retains V. Flipping every texture or changing mask packing would break correct cases. The [prior paired trial](../SurfaceMatch/README.md) counts 2,328 **common** eligible GLB points, not the live-only population. Separate primitive chart differences are not packing failures.
3. **Material and lighting choices remain distinct.** Normal strength, ambient occlusion, metal and smoothness remaps differ even on correctly registered samples. Cloud cutout versus blending, city emission masking and low-tier key shadows also differ. Neither the source checks nor the software probes establish native visual parity.
