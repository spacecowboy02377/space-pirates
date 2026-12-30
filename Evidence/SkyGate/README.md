# SkyGate — active HDRI preflight

From `D:/space pirates` run `python -B Tests/SkyGate/check.py`. This refreshes [report.json](report.json) using Unity 2022.3.57f1's managed modules, Roslyn and Mono plus existing `Tests/UnityCompile` package references (HDRP 14.0.11). Intermediate files are private to this directory and removed on exit. No project build or Editor launch.

**Reproduction:** Before the change, the low-key fallback passed but the actual matched choice threw `Solar render check: dynamic HDRI lighting`. Merely switching cube lookup still admitted the other sky's yaw and key. The repaired `RenderChecks.CheckTier` calls `CheckSkyAndPost` after each volume stack update. It checks the selected cube by identity and exact asset path, yaw within 0.01° modulo 360°, key travel direction and `_SolarSunward` against independently calibrated disk axes. The original cubemap remains mandatory and must resolve to its own path even when inactive.

| Loaded cubes | Required active cube | Yaw | Unit vector toward sun | Rejected controls |
|---|---|---:|---|---:|
| Both | `Surface/SkyFlight` | 0° | (-0.4078442, 0.8355831, -0.3680545) | 23 |
| Original only | `Surface/Sky` | 187.16° | (-0.7405143, 0.3173047, -0.5924156) | 22 |

- The current rendering and editor scripts compiled as separate assemblies with warnings treated as errors, including the runtime and editor entry-point contracts. `ImportContract` executed against **23** real required files. `SkyFlight` was not added. When staged, the existing SkyImport callback fixture also ran: 11 stale settings repaired, four invalid imports rejected. An unloadable alternative falls back at runtime but a malformed supplied asset still fails strict import.
- The behavior probe links the actual LightRig sky, axes, key and global assignment, post settings, original-resource guard and editor sky checks. It uses recording substitutes for native resources, transforms, shader state and volume slots, with SkyImport's managed Z-X-Y Euler conversion. Each bad case must throw `BuildFailedException` for the specified reason. Controls include a wrong cube with a valid path, a misrouted original while matched is active, swapped and reversed keys, wrong yaw and haze, and disabled baseline environment, exposure or post effects.
- Separately, the SkyImport `assets()` and `luminance()` checks on the staged RGBE files using the recorded `PICK` values gave maximum disk offsets of 0.000753° matched and 0.001210° fallback. `python -B -m unittest discover -s Tests/Rendering` passed 13 tests. `python -B Tools/Rendering/check_surfaces.py` and `python -B Tools/Rendering/check_shaders.py` passed.

**Limits:** No native `BuildGame.Validate`, Unity scene or volume blending, actual asset import, BC6H samples, GPU or player rendering. Source-disk agreement is not a rendered-image result.
