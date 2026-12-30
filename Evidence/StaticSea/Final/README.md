# StaticSea — current two-client CPU regression

From `D:/space pirates`:

```sh
python -B Tests/StaticSea/check.py --strict
python -B Tests/StaticSea/check.py --strict --negative-control  # expected exit 1, no evidence replacement
python -B Tests/StaticSea/check.py --strict --pole-sweep        # live near-pole regression, currently exits 1
```

**Staged `Surface/SkyFlight.hdr`: 80/80 standard gates passed; 20/20 bad controls rejected.** The separate **live pole sweep failed 4 gates (84/88)**. It uses no fault injection. See the witnesses and proposed camera correction below.

The first 27 names and upper limits match the archived `../report.json`; applying them to the archived values still rejects the same 13 cases. Controls substitute bad behaviours into the current measurements, not old binaries or hand-entered failures. The new controls detect a fixed close shoulder (10.167 m), stale world aim (4.994 m) and reversed vertical roll (398.682 px). Standard runs fail if any bad control is accepted. The explicit negative run returned 1 without changing either report or CSV.

`report.json` contains per-gate values, witnesses, intervals, settings, shader results and hashes. `lap.csv` samples each 10° crossing; gates use the full run. The sweep writes `pole-report.json` and `pole-lap.csv` with the same inputs and lap. Original evidence one directory up is untouched.

## What changed in the measurements

Keelwing forward-only `World.Launch` / `Navigate` at 30 Hz, 4,841 poses over 360.065°. Positions use shared simulation coordinates. Pixels use a 1920×1080, top-origin pinhole and settled poses unless noted. Centre visibility tests the opaque Earth and Moon spheres, not foreground hulls.

| Measurement | Current | Fault injected |
|---|---:|---:|
| Key directions | 0.0000071° apart | 38.262° |
| Sun centres, +36° Unity / −36° Flight helm | ≤0.03369 px in 750 shared ticks | 776.63–809.90 px in 386 shared ticks |
| Tangent shadow bearings, both above tangent | ≤0.000018° | 55.476° |
| Earth occultation disagreements | 0 ticks; 1,271 blocked each | 1,064 ticks |
| Moon phase difference | ≤0.000009° | 38.262° |
| Earth / cloud / Moon landmarks | ≤0.000033° | 180° mirrored quarter meridian |
| Horizon / focus lock | ≤0.00114 / 0.00155 px | 3.90 / 335.74 px |
| Flight reflected cloud UV | ≤0.000118°, including cloud-only hits | 1.383° using ground hit |

Neither sun enters the default helm frame. Both clients use 51° helm, 34° battery and 47° lookout. For a level focus lock the shoulder is `−16 * min(1, zoom / 96)` metres: −12 m at the default 72 m, not a constant −16 m. The unnormalised cross product makes it vanish at vertical. The 1 mm tolerance is unchanged. Floor stress at each client's legal extreme includes a smoothed 180° reversal and zoom restoration. Near-plane corners clear the 992 m haze shell by at least 0.181 m even at 32:9 and 58°. Unclamped near-inclusive Earth intrusions were 10.58 / 18.20 m.

The recorder keeps the `OrbitalStage` constructor's `try`/`catch`, removing unrelated art statements rather than the enclosing block. The real session writers populate `Readout`, including `cooling`; CS0649 is not suppressed. Twelve extra cases use an in-memory `GameSession` and `Instruments.Press`/`View` with both stages. They cover 35/96/132 m zoom, inclined focus, vertical locks in both directions, a moved local aim section, distant world aim, and parked gun/lookout views. Maximum eye, basis, screen and sun errors were 0.000118 m, 0.000075°, 0.00216 px and 0.02966 px respectively.

## Live near-pole failures

`pole-report.json` → `poleSweep.{focus,watch}` records the input poses, raw up vectors, worst sun witnesses and maxima. Both eye gates pass (1 mm). The failing limits are 0.001° for camera basis and 0.1 px for projected sun. The following are **not** injected faults:

- **Focus:** `Unity/Assets/Scripts/Client/OrbitalStage.cs:186–188` and `Playtest/src/stage.js:187–189` independently compare the squared transverse component with 0.0001. Around this cutoff, 23/200 locks choose different up vectors. Peak basis error is 174.435°. The worst sun case, `focus/-1/20`, has only 0.00000469° of forward error but 171.244° of roll disagreement: C# uses negative hull forward and Flight uses hull up. The sun moves 416.422 px. A double-precision reconstruction from the raw C# inputs before `LookRotation` still yields 416.422 px.
- **Lookout:** `watch/0.002` is 2 mm off-axis at 90 m above slot 2. `verticalSight` is false on both clients. The up and look vectors are nearly parallel (`OrbitalStage.cs:182`, `stage.js:183`), making roll unstable. Worst basis and sun errors are 0.337799° and 1.670566 px over nine offsets. The raw-input reconstruction still gives 1.150721 px. Do not broaden the gameplay `verticalSight` condition in `Session/Telemetry.cs:60` to hide the camera issue.

### Proposed correction, tested only in the recorder

Share one hull-local roll reference in the presenter readout for focused helm and unparked lookout. Compute it before the clients transform the ray separately. Keep eye, target, FOV, range, trim and firing decisions unchanged. Use a validity bit if needed to distinguish a missing reference from the zero pole sentinel.

```text
origin = focus ? S.At(0, S.design == 2 ? 3.9 : 6.1, 0) : S.At(mount.x, mount.y, mount.z)
d = unit((focus ? readout.point : readout.aimPoint) - origin)
C = cross(S.Up(), d)
pole = focus ? dot(C, C) < 0.0001 : readout.verticalSight
rollRight = pole ? zero : World.Local(S, unit(C))
```

At zero, both clients use `dot(at-eye, up) > 0 ? -forward : forward` as camera up. Otherwise rotate `rollRight` into the displayed hull frame as `R` (reflect X once in Flight). At lookout use `R′ = R`. At focus preserve the shoulder: `s = min(1, zoom/96)`, `rise = dot(up, displayedFocusDirection)`, `R′ = (zoom + 22*s*rise)*R + 16*s*cross(up, R)`. Set the up hint to `normalize(cross(at-eye, R′))`. Reverse **both** cross-product orders in Flight because of the reflection.

`Tests/StaticSea/Lap.cs::RollProbe` and `Tests/StaticSea/poles.mjs::alternate` compare this change separately on the captured Keelwing cases. Across all 209 samples the alternate maximum was 0.000061° or less and 0.03030 px or less. The `alternate*` results never feed the live gates. No production fix was applied; this is a CPU diagnostic, not native player validation.

## Coverage and limits

- Unmodified managed Editor and Windows player references exercise `LightAxes(true)` and `GlobePose`; the Editor also exercises the importer settings. Roslyn links the current rig, globe mesh, stage and camera logic to recording sinks for native calls. Rotation primitives use managed equivalents. Three r174 supplies the actual camera, lights, shadow frustum, materials and mesh. The device and asset acquisition are isolated. No native Unity process, game saves or project builds.
- Both files present selects the matched cube at 0°. In an isolated original-only set the old cube at 187.16° agrees with its own key within 0.00121° **but remains 38.26° from Flight**. With neither file, the rig warns and uses Flight lights without a disk. `--candidate` explicitly substitutes `Evidence/SunMatch/SkyFlight.hdr` in scratch and writes only `candidate-*` results; it is not a staged pass.
- 33,514 independent panorama samples, 68 live Flight dome taps, and installed HDRP/Core rotation and lat-long functions checked at both yaws. D3DCompiler folds live haze HLSL with measured inputs; offline SwiftShader evaluates the GLSL. Maximum pre-postprocess RGB error 6.44e−7 across 16 samples. The fallback comparison supplies its own low axis to GLSL to isolate the shader equation. Reflection taps include four cloud-only rays in 32 cases.
- This is not native cubemap import, compressed texels, rendered shadow maps, SSR coverage, temporal or framebuffer parity. No celestial bodies cast shadows; occultations are geometric. Economy disables Flight shadow maps, while HDRP retains the key and disables contact shadows. Night emission, cloud cutout versus transparency, near clips (0.10 / 0.14 m), pitch/zoom ranges and temporal filtering still differ. The nadir reflection point is offscreen all lap.
