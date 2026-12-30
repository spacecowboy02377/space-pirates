# Native optics — managed delivery audit, Unity 2022.3.57f1 / HDRP 14.0.11

**One editor-startup defect; no demonstrated clean Windows tier blocker.** With an existing Orbit scene, `BuildGame.OpenFirstScene` (`Unity/Assets/Editor/BuildGame.cs:26–46`) can skip `Prepare` when either `UnlitEmissive.mat` or `UnlitAlphaEmissive.mat` is missing. `RenderAssets.Installed` checks plain Unlit, not those two generated templates. Player IL shows **nine** direct `Resources.Load<Material>` → `new Material(source)` calls (3 + 6), including `Berth` and `InterceptField`, which `OrbitalStage` constructs on entry (`Client/OrbitalStage.cs:38–56`). No fallback in those calls. A missing source can block stage setup; a native exception was not observed.

**Action:** review [required-materials.diff](required-materials.diff). Two additional existence checks in `RenderAssets.Installed` route incomplete catalogs to existing preparation. No shared file or performance settings changed. Normal Windows builds already regenerate the templates (`RenderAssets.cs:127–146`). The test does not claim either asset was absent from an actual imported project.

From `D:/space pirates`, offline, no Editor:

```text
python -B Tests/NativeOptics/check.py                 # frozen baseline: exit 1; two incorrect accepts
python -B Tests/NativeOptics/check.py --candidate     # private patched copy: exit 0
python -B Tests/NativeOptics/audit.py                 # private dual build + probes: exit 0
git apply --check Evidence/NativeOptics/required-materials.diff
```

[Red](red.json) / [green](green.json): remove each required resource separately from the complete generated catalog; restore it; reject a missing global registration. The actual production predicate ran on standalone Mono with simulated asset handles. [audit.json](audit.json) records candidate/source hashes, registration paths, stripping decisions, fixture inputs and controls. No generated binaries retained.

## Resolved settings

`Unity/ProjectSettings` contains only `ProjectVersion.txt`, not serialized quality levels. The installed 3D template supplies Very Low, Low, Medium, High, Very High and Ultra. The real `RenderAssets.Prepare` callback cleared a conflicting pipeline on each fixture, set AA 0, All shadows, DistanceShadowmask, and selected one global linear deferred HDRP asset. This tests the callback, **not** native enumeration or persisted settings. All tiers therefore use the same pipeline. [matrix.csv](matrix.csv) repeats Cinema → Lean → High → Cinema on each fixture (24 checks); menu names are from `CanvasHud.cs:100`, not Unity quality names.

| Game tier | TAA | Opaque SSR with history | Sun contact samples | Sun distance / cascades / map | Temporal AO steps | Object blur samples | Bloom |
|---|---|---|---:|---|---|---:|---|
| Lean | Low | Off | Off | 130 / 2 / 1024 | 4 half | 4 | quarter |
| High | Medium | Approximation 32 | 10 | 230 / 3 / 2048 | 6 half | 8 | half |
| Cinema | High | PBR accumulation 64 | 16 | 360 / 4 / 2048 | 16 full | 12 | half, HQ prefilter |

- Real HDRP frame aggregation/sanitization and Core `OverrideData` blended 18 active scalar overrides from the GUID-linked package default profile (not arbitrary custom profiles) under the priority-100 global `LightRig` volume. SkyFlight is a supplied cubemap handle. Sky/probe and direct specular frame gates stay on, dynamic HDRI, fixed EV 14, ACES, nonvolumetric fog, bloom 0.12, AO 0.72/1.05/1.05. No probe capture, history texture or pixel test.
- `HDCamera.UpdateAntialiasing` and jitter eligibility ran on Windows player references with supplied game-camera inputs. Camera, object and transparent-write frame gates stay on. Blur active at 0.32, velocity 2–38, camera blur off. `HDRenderPipeline.PostProcess.cs:1667–1676,3516–3531,3750` restricts anti-ringing to High **TAA** and skips blur on reset or without animation. History state was supplied, not rendered. `BaseUnlitAPI.cs:377–385` explains why a disabled deformation pass alone does not prove missing transform velocity.
- Contact shadows use the separate volume, frame and directional-light mask (0/1/1), length 0.22, opacity 0.72, end 85, fade 18. `LightLoop.cs:889`, `HDGpuLightsBuilder.LightLoop.cs:216–231`, `ContactShadows.compute:153–158`: do not turn on the unrelated full screen-space shadow feature. `HDShadowManager.cs:222–227` defaults to medium filters and a 2048 directional cap.
- Opaque SSR uses 0.39–0.63 smoothness and sky fallback. Transparent SSR off. `GetReflectionsMode` returned Off on first frame or missing history. With valid history it selected ScreenSpace only above Lean. PBR also requires history beyond one valid frame (`HDRenderPipeline.RaytracingReflection.cs:68–93`, `HDRenderPipeline.LightLoop.cs:1234–1275,1393–1402`).

## Build, registration and stripping

- Compiled installed Core/HDRP runtime sources and all project C# separately against editor and Windows Mono assemblies. Executed managed importer policy for 23 surface files, plus 288 OpticsPolicy checkpoints across 30 simulated voyages and 8 controls. Private UI test doubles accommodate the newer Placards API; no gameplay/UI, native import or player ran.
- Read-only Cecil checks traced initialization/menu attributes, `QualitySettings.ForEach`, global `Ensure → UpdateGraphicsSettings → RegisterRenderPipelineSettings<HDRenderPipeline>` and both serialized resource fields. The installed global postprocessor called a stand-in `Ensure` for reload and GraphicsSettings import, not an unrelated import. `RenderAssets.cs:92–116` requires persistent settings and promotes the package profile to `SolarDefaults.asset` unless a custom profile exists. Native callback scheduling, registration and serialization remain unverified.
- Executed installed Core build-asset selection, HDRP `OnPreprocessBuild`, common/Lit/raytracing and shader/compute stripping rules against the prepared settings, simulated native handles, keywords, release flags and no extra scene/label assets. Inheritance included the global asset; partial and complete overrides selected the expected sets. Verified 12 runtime GUIDs against installed shader sources and checked declared passes, kernels, keywords and pipeline tags. **29 representative keep / 8 strip** decisions matched, including disabled SSR and motion controls. No-current-HDRP also activated the disabled compute stripper. This is not Unity's final variant inventory, shader compilation or a guarantee of `shader_feature` retention.
- `Tools/Build-Unity.cmd:10` calls `BuildGame.Windows`, which does strict preparation + `CheckMaterials`, **not** `CheckRig`. `Validate` runs both. `SmokePlayer.Build` calls `Validate` but `FrameProbe.cs:114` selects tier 1 only. Native acceptance, if separately authorized: in a disposable prepared copy omit each template on a fresh editor session and verify regeneration; confirm quality inheritance, inspect the build's variant log, and compare warmed moving frames for all three tiers. No Editor, import, build of a Unity player, graphics device, Hub or network was used here.
