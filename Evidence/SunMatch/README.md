# SunMatch — Flight → HDRP, offline

**The matched sky is a private candidate, not a staged Unity asset.** `SkyFlight.hdr` is a 4096×2048 RGBE reprojection of the original, not a newly painted disk. CPU projection of the StaticSea alternate helm at tick 3128 puts its centroid **0.029 px** from Flight instead of **776.69 px** at 1920×1080. See [projection.png](projection.png) and [report.json](report.json). The 51° candidate lens is an explicit comparison assumption; the baseline used 52°. This is not a player screenshot.

## Integration boundary

- `LightRig` selects `Resources.Load<Cubemap>("Surface/SkyFlight")` at **0° yaw** for both the visible sky and HDRP environment. The integrating owner must stage this candidate separately at `Unity/Assets/Resources/Surface/SkyFlight.hdr` and apply `SurfaceImporter.Kind.Sky`: linear, TextureCube, AutoCubemap, BC6H, no importer convolution, mipmapped. The existing importer only recognizes the original; the managed `ImportContract` expects exactly 23 required paths. Handle the optional path separately rather than making a 24th required input. Do **not** replace `Surface/Sky.hdr` or change Flight's asset manifest.
- Until then, the existing shared cubemap keeps its original 187.16° yaw and low key together. Applying only the high key would leave a detached disk. With neither cube imported, the existing warning/direct-only path uses Flight's lights. No duplicate sky mesh or second sun is introduced.
- The new path uses the Flight key and rim directions and sRGB colors, preserves the calibrated 72,000 lux key and transfers the rim/key intensity ratio `1.37/3.1`. `_SolarSunward` is the unit **toward** the selected light in Unity world space; the light transform points the other way. The haze uses that global on both paths. The material retains `_Tint` (now neutral by default) and the existing stage `_Gain=4.2`, normalized to Flight's 1.72 rim radiance. Keep 4.2 when wiring. The shader's unbound preview points at the original sky.
- The parent owns globe geometry, shell radius, camera, Earth city-light masking and any asset wiring. Flight's 992 m shell and its separate Earth night mask `1-smoothstep(-.26,.22,dot(normalWS,sunward))` are not implemented by moving the light. An additive shell cannot subtract existing daytime Earth emission. This changes orientation and haze, not HDRP's light transport: Flight separately caps PMREM input channels at 8 and lifts the visible sky's shadows. The private panorama preserves scene-linear radiance rather than applying either operation to both paths.

## Angular solution

`Tests/StaticSea/sky.mjs` runs the real Orrery, RGBELoader and Three r174 material uniforms. Its `A` is the Flight world → original atlas rotation, identical for the sky and PMREM. Map Unity vectors to Flight using `H = diag(-1,1,1)` exactly once. `S` swaps X/Z to convert a Three-style lat-long texel direction `d = (cos λ cos φ, sin φ, sin λ cos φ)` to the corresponding Core RP cubemap ray. At zero HDRP yaw, the new texel samples the original atlas at **`A H S d`**. The two reflections cancel; the determinant is 1 to the precision of StaticSea. `report.json` records the matrix in rows. The baker resamples at pixel centers with periodic longitude, clamped latitude, bilinear linear radiance and RGBE re-encoding.

`HDRISkyRenderer.GetParameters`, `HDRISky.shader::GetColorWithRotation` and `SkyUtils.hlsl::RotationUp` in HDRP 14.0.11 rotate around Y only. The original disk latitude is +18.50001°. Flight's reflected unit key is **(−0.40784412, +0.83558308, −0.36805445)**, bearing **227.935673°** (atan2 X,Z), elevation **+56.676602°**. Even the best yaw alone misses by 38.176588°; the prior key missed by 38.261742°.

## Reproduce and verify

From `D:/space pirates` with the existing Python/NumPy/Pillow, Node/Three, Unity managed references and Windows D3DCompiler:

```text
python -B Evidence/SunMatch/reorient.py
python -B Tests/SunMatch/check.py
python -B -m unittest discover -s Tests/Rendering
python -B Tools/Rendering/check_shaders.py
```

The first command only writes the private candidate; two runs produced identical SHA-256 `b031e44a0d6ed19bc72bc1b3211a82e48f57ac20b2f5d10c9d06aad40101eabc`. Original SHA-256 remained `9ad33f686c1f6b8e104edf44d2e81bb966057f0f2555fb4a312cc8e30108f2bd`. The second command reads the completed StaticSea report and lap, not its old assumptions about mutable globe/camera code. It compiles the actual rig, Finish and runtime contract against Editor and standalone managed modules in disposable local directories, runs `LightAxes(true)` and the real managed sky policy, and checks the native-only binding assumptions. It requires the existing `Tests/UnityCompile` references, not a shared rebuild.

- RGBELoader measured 50%, 10% and 1% peak disk errors of **0.000349°, 0.000408°, 0.000750°**. The 10% centroid is at −132.063586°, +56.676572°. The original fallback still agrees with its own disk within 0.00122°.
- All 33,514 sampled texels, including seams, poles and disk, agree within 0.390% of local peak channel after RGBE quantization. Solid-angle integrated per-channel radiance changed by less than 0.037%.
- Both managed targets returned the same sun and rim axes, each within 0.000002° of live Flight. The 37 recorded lap samples agree on geometric Earth occultation; maximum projected shadow bearing error is 0.000022°. No eclipse rendering is inferred.
- The live haze HLSL compiled against installed HDRP headers. Eight constant-folded D3D11 samples across night, terminator, day and limb matched the live Orrery GLSL equation translated only for HLSL syntax, to disassembly precision. These are pre-tonemap comparisons; no graphics device was opened. All 13 existing rendering tests and the separate 23-input managed import contract passed.

No native Editor launch, asset import, shared build, binary patch, or Flight source change. AutoCubemap orientation follows the same Core RP lat-long convention as StaticSea; actual imported texels, BC6H, ShaderLab variant retention and final images still require native validation by the integrating owner.
