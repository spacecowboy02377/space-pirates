# Solar renderer — Unity 2022.3.57f1 / HDRP 14.0.11

## No-editor verification

From `D:/space pirates`:

```text
python -B Tools/Rendering/verify.py
python -B Tools/Rendering/check_surfaces.py
python -B Tools/Rendering/check_shaders.py
python -B -m unittest discover -s Tests/Rendering -v
python -B Tools/Rendering/verify.py --project
```

- `verify.py` uses the installed Roslyn compiler to compile the real UI/Core/Config/VFX/HDRP sources against the editor and Windows x64 Mono assemblies separately. It checks package paths, serialized HDRP resource references, Lit properties and shared API contracts. The editor check also runs `ImportContract` under the installed Mono runtime, exercising Unity's managed texture settings for all 23 surface paths, including reimport decisions for stale settings. It does **not** run Unity.exe or the native importer.
- Burst and Mathematics come from the project's package cache or `%LOCALAPPDATA%/Unity/cache/packages/packages.unity.com` (override with `--cache`). Temporary assemblies are confined to this folder and deleted on exit. `--mode player` or `--mode editor` checks one target. `--project` includes all game scripts, including `Solar.Flight` and its dependencies; there are no placeholder classes.
- `check_surfaces.py` inspects the actual PNG and RGBE inputs with Pillow, including the cloud alpha coverage at the runtime cutout. The test suite includes invalid and incomplete input cases.
- `check_shaders.py` uses Windows `d3dcompiler_47.dll` and the installed HDRP headers to compile the haze, both HDRI sky passes (probe and camera), and selected D3D11 Lit passes for Earth, clouds, hulls, cloth and glass. Tests disassemble the bytecode to check texture bindings, exposure, alpha discard and motion output. This is not a ShaderLab import or a test of Unity's final shader stripping.

Use Python 3.10+ on Windows. None of these checks launches the editor, tests the AssetDatabase, builds a player or renders a frame.

## Once the editor is licensed

Open `D:/space pirates/Unity` normally. After import and successful script compilation, the first clean editor session prepares and opens `Assets/Scenes/Orbit.unity`. The scene contains exactly one active object with `Transform` and `Solar.Flight` from `Assets/Scripts/Client/Flight.cs`. Flight creates the camera in `Awake`; an empty Scene view before Play is expected. No dirty or unrelated scenes are closed by automatic setup. The **Solar** menu offers the same actions explicitly. Move an incompatible custom `Orbit.unity` aside instead of overwriting edits.

PowerShell, with the project closed in other editor instances:

```powershell
$unity = 'C:/Program Files/Unity 2022.3.57f1/Editor/Unity.exe'
$project = 'D:/space pirates/Unity'
& $unity -batchmode -quit -projectPath $project -buildTarget Win64 -executeMethod Solar.BuildGame.Prepare -logFile -
& $unity -batchmode -quit -projectPath $project -buildTarget Win64 -executeMethod Solar.BuildGame.Validate -logFile -
& $unity -batchmode -quit -projectPath $project -buildTarget Win64 -executeMethod Solar.BuildGame.Windows -logFile -
```

Each command stands alone. Use an HDRP-capable graphics device; do not use `-nographics` for the rendering checks. `Prepare` warns about incomplete surface art so work in progress can still open. `Validate` and `Windows` require all 23 surface files, test imported resource paths and compare runtime material keyword sets with retained variants. Clouds use coverage-preserving mipmaps at alpha 0.42; mask alpha stores smoothness and must not use coverage preservation. The planet checks construct validated clones; they do not launch `OrbitalStage`.

`Validate` also repeats camera setup and checks the lights, camera overrides and effective volume stack for all tiers in a disposable additive scene. `Windows` builds a non-development Mono x64 player and checks the report and `D:/space pirates/Builds/Windows/SolarCutthroats.exe`. Distribute its entire containing output folder, not the EXE alone.

Preparation sets linear color space, the global HDRP asset, shadow/AA settings on all quality levels and the one-scene build list. It generates `SolarHDRP.asset`, a project copy of the stock default profile if needed, and Lit/Unlit shader variants in `Assets/Scripts/Rendering/Resources/SolarRendering/`. The HDRP package registers its own global settings during import. Unity writes its usual asset metadata and project settings when these commands run.

## Runtime contract

```csharp
Solar.LightRig.Setup(camera);        // after creating the gameplay camera, not per frame
Solar.LightRig.SetQuality(1);        // 0 economy, 1 balanced (default), 2 high
Material hull = Solar.Finish.Get("metal", tint, metallic, smoothness, emission);
meshRenderer.sharedMaterial = hull;
```

- Call on Unity's main thread. Treat returned materials as immutable, shared instances. Use a private clone or property block for animated changes, not new cache keys per frame. Both color arguments are sRGB; HDR emission can exceed 1. Supply tangent vectors and UV0 on procedural meshes. Keep moving renderers on `MotionVectorGenerationMode.Object`.
- The Resources materials retain mapped emissive (Earth) and mapped cutout (clouds) combinations too. After changing a clone's textures or surface switches, call `UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat)` to update its shader keywords and render state. In particular, alpha-clipped Lit uses depth equality in the deferred GBuffer pass; enabling `_ALPHATEST_ON` alone is insufficient.
- `metal`, `gold`, `wood`, `cloth`, `glass`, `rock` resolve under `Assets/Resources/Surface/`. Base maps are sRGB grayscale; `_N` is a linear +Y tangent normal, `_M` is linear metallic/AO/detail/smoothness. Cloth is double-sided. `glass` with tint alpha below 1 uses transparent blending, not ray-traced refraction. Unknown keys produce plain tinted Lit materials.
- The authored `Sky.hdr` has a 0.533° solar disk at longitude 58.5°, latitude 18.5°. Lighting rotates its CoreRP lat-long direction to the planet haze's azimuth, with a fixed daylight exposure and cool unshadowed bounce. The importer keeps the four named planet maps at up to 4K, with longitude repeat, latitude clamp and straight cloud alpha. Camera blur is excluded; object velocity, ACES, atmospheric depth, TAA, bloom, AO and sky reflections remain enabled across tiers. Economy drops on-screen reflections and contact shadows. High uses accumulated SSR and HDRP's higher sampling presets.
- After a real build, inspect the sun/disk alignment, the planet limb, sail backs, moving hulls, glossy highlights, and the three tiers in the player. Offline checks cannot verify GPU timing, visual tuning or the final shader-variant set.
