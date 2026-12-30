# SkyFlight · optional HDRP import

From `D:/space pirates`, run `python -B Tests/SkyImport/check.py`. Requires the staged HDR, Python with NumPy/Pillow, Node with the existing Flight dependencies, and local Unity 2022.3.57f1 managed references and package cache. No Editor launch. Rewrites [report.json](report.json) and [Asset-check.json](Asset-check.json); private compile directories are removed.

- The 4096×2048 staged RGBE is byte-identical to `Evidence/SunMatch/SkyFlight.hdr`. Both panoramas passed full scanline checks; a truncated copy failed. The original hash is unchanged. The release audit and managed `ImportContract` still require **23**, including `Sky.hdr`.
- `SurfaceImporter` ran against real managed settings and an in-memory asset store. Absence was accepted; adding the matched file imported only that path. Both skies use linear BC6H, AutoCubemap, mipmaps and no convolution. Each of 11 stale settings triggered one synchronous repair. A non-2:1 source, missing cube, failed repair and missing original each warned in preparation and failed strict validation.
- The probe compiles the real `LightRig` sky, axes and post methods with recording resource/volume calls and managed Z-X-Y Euler math. Both cubes → `SkyFlight` at 0°; matched missing or unloadable → `Sky` at 187.16°; neither → direct-only warning. The selected multiplier cancels fixed exposure. The matched key agrees with the live CPU Orrery after one X reflection.
- Linear Rec.709 Y at the selected key vs the other key: **52,346.21 vs 0.00206** matched, **52,858.21 vs 0.00169** fallback. Maximum solid-angle/luminance centroid errors at 50/10/1% peak: **0.000753° / 0.001210°**. Mean Y ratio **1.00008167**. These are source texels under Core RP lat-long conventions, not native BC6H samples or rendered pixels.

Both full managed targets passed. Also passed `python -B -m unittest discover -s Tests/Rendering` (13), `python -B Tools/Rendering/check_surfaces.py` and `python -B Tools/Rendering/check_shaders.py`.

**Native follow-up:** At verification, `Unity/Assets/Editor/RenderChecks.cs:170` still compared the runtime sky only to `Surface/Sky`. `BuildGame.Validate` needs to check the selected cube and yaw while preserving the required original. Native import, BC6H output and player rendering were not run.
