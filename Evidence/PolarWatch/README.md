# PolarWatch · Solar 04.3

**The four historical cross-client failures are fixed. Both cameras can still roll nearly upside down together during ordinary play.** These are different tests. The first compares clients at the same pose. The second follows one camera across consecutive poses without changing target. No product patch: the historical issue was already resolved; this is the requested reproducer of the remaining singularity.

## Run from `D:/space pirates`

```sh
python -B Tests/PolarWatch/run.py --only-static     # historical contract only; exits 0
python -B Tests/PolarWatch/run.py --only-crossings  # .NET 8 + Three, continuity red; exits 1
python -B Tests/PolarWatch/run.py                   # both, publish 04.3 evidence; exits 1
python -B Tests/PolarWatch/run.py --workspace       # same checks on frozen working tree, separate workspace-* files
```

The short commands don't replace reports. The full commands retain only JSON; the frozen inputs, generated linker output and recordings are disposable under this directory. Production sources for the default run come from `Builds/Milestones/Solar-Cutthroats-04-3-developer.zip`, not an in-progress edit. [Inputs](inputs.json) includes the kit SHA-256, runtime source hashes, unshipped files and divergence at capture. [Workspace inputs](workspace-inputs.json) describes the independent working-tree copy. Neither path writes to historical evidence or existing tests.

The shipped kit contains 63 runtime C# files and 35 Flight JS files. The working tree had six changed runtime files and one extra JS module at its verified capture; its [historical results](workspace-static.json) and [crossing results](workspace-crossings.json) were byte-identical to the kit's. A working-tree run during a concurrent edit was discarded by the input-hash check and repeated on a stable snapshot. The new probe ran on .NET 8.0.21 (SDK 8.0.408) and Node 20.11.0 with Three r174.

## Historical contract — unchanged

Use [SkyRelease's pole report](../SkyRelease/release/StaticSea/Final/pole-report.json) for the failing baseline. [StaticSea/Final's README](../StaticSea/Final/README.md) describes that failure, but its adjacent [JSON](../StaticSea/Final/pole-report.json) was regenerated later and already passes. On 04.3 the original strict run passes 80/80, the strict sweep passes **88/88 including those 80**, and 20/20 original negative controls are rejected. [Per-gate before/after and controls](static.json) preserves names, values, units, limits and witnesses; the runner checks the historical `gates.py` hash. The explicit `--negative-control` run must exit 1 and leave the scratch reports intact.

| Historical gate | Limit | SkyRelease / shared reference disabled | 04.3 |
|---|---:|---:|---:|
| Focus eye | 0.001 m | 0.000109595 | 0.000109595 |
| Focus basis | 0.001° | 174.435173 | 0.000060093 |
| Focus projected sun | 0.1 px | 416.422087 | 0.028424 |
| Lookout eye | 0.001 m | 0.000090762 | 0.000090762 |
| Lookout basis | 0.001° | 0.337799 | 0.000028603 |
| Lookout projected sun | 0.1 px | 1.670566 | 0.030337 |

**Causality check:** the .NET 8 replay uses the unmodified `StaticSea` `Sightlines(true)` and `poleSweep` cases (200 focus + 9 lookout), actual panorama centroids and Three projection. A separate disposable compilation sets only `r.rollReady=false` in a copy of `Telemetry.cs`; both stages then use their existing fallback paths. It reproduces all four red gates while both eye gates still pass. Neither the old recorder's `alternate*` predictions nor an injected fault feed live results. Production `Session/Telemetry.cs::RollReference` already computes the common hull-local reference. `Client/OrbitalStage.cs::FrameCamera` and `Playtest/src/stage.js::observe` use it with the shoulder correction and one X reflection.

## Remaining temporal failure

**Shortest route:** fresh Free sail Keelwing, P for Anchorage, Y target view, hold S in reverse. S cancels the course but leaves the same port lock. No turn, retarget, docking, pause or mouse orbit. At world tick 160→161 the port ray in the hull frame changes from `(0,58.099743,−0.957954)` to `(0,58.100155,−0.514392)` m. Its direction turns **0.437°**. `rollRight` changes from `(−1,0,0)` to the zero fallback as the transverse length squared drops below `0.0001`. The settled camera's up vector turns **172.260°** with only **0.523°** of forward change. An off-axis point 9 m beside the lock jumps **158.396 px** at 1920×1080. With interpolation, peak single-frame up changes are **77.725° managed / 80.824° Flight**, on ticks 162 / 161. A five-tick D turn before the route avoids the pole and the inversion.

**Lookout without pose injection:** `[2/watch-spawn/up]` begins with both ships at `World.Launch` defaults. Two captains put both watches on standby. The observer holds D for six ticks then releases. The Silk Knife holds E for 135 ticks, adding D for the first 48, then coasts for 55 ticks. Select it and take starboard lookout (`look:2`, hull section). The rival taps W for eight ticks then releases. Across tick 361→362, the view ray turns **0.307°** but the normalized right vector almost reverses, producing **178.458°** settled up rotation and **318.012 px** marker travel. The largest filtered steps are **81.171° / 84.097°**. `verticalSight` stays false. Both hulls are intact, visible and within legal lookout range. No broadening of gameplay trim conditions is justified.

The [crossing report](crossings.json) covers 8,640 paired frames, four observer designs (02/05/10/24), both above and below and six routes. The port and two-captain spawn routes need no assigned positions or headings. For the lower port view climb for 210 ticks first; the lower rival descends instead, and Shearwater turns for seven ticks. The separate controlled lookout fixtures set one initial pose 90 m above or below the mount, 1.5 m astern, with the listed side offset, then use one W tick. All motion thereafter is `World.Act` → `GameSession.Tick`, not an animation curve.

| Route (eight tracks each) | Largest settled up step, above / below | Largest filtered up change in 100 ms, managed / Flight | Inverting tracks per client |
|---|---:|---:|---:|
| Port, spawn | 172.264° / 167.797° | 147.245° / 150.066° | 8 |
| Port, five-tick turn control | 2.512° / 2.321° | 8.194° / 7.489° | 0 |
| Lookout, spawn | 178.458° / 139.953° | 150.166° / 152.440° | 8 |
| Lookout, controlled 0 m | 179.959° / 179.957° | 150.234° / 153.067° | 8 |
| Lookout, controlled 0.02 m | 95.337° / 95.339° | 107.167° / 114.246° | 8 |
| Lookout, 12 m control | 0.250° / 0.250° | 0.824° / 0.751° | 0 |

The new inversion check is distinct from StaticSea. It rejects a change of hemisphere (≥90° in camera up or projected marker direction relative to the lock) in a settled step or in three 30 Hz intervals with filters running. The input turns less than 1° per tick; both filtered forward vectors turn less than 2° per 100 ms in this run. **32/32 crossings invert on each client; 0/16 controls do.** Even the 20 mm near miss inverts, without any sampled `verticalSight`. This is a discontinuity of the shared roll reference, not a disagreement between renderers, a zero-length forward vector, a sky error or a lost lock.

Across those same poses the settled agreement gates pass: eye ≤0.000307 m, basis ≤0.000162°, FOV equal, target and off-axis marker projection differences ≤0.001284 px. These use the original 1 mm, 0.001° and 0.02 px sight gates. The historical 0.1 px sun limit is separate. The filtered streams intentionally retain different response rates and are **not** subject to the settled-pose parity contract. All seven geometry gates and all eight control-route gates passed; all 16 crossing-route continuity gates failed. These 31 new gates are not part of the original 88.

## Scope

The new harness uses installed .NET 8 Roslyn with Unity's managed `Vector3` and quaternion types. Existing `StaticSea/Link.cs` extracts the actual stage methods. The established recorder substitutes native transform, `LookRotation` and `Slerp` calls with managed sinks/math. `Ocean.snapshot`, `Vessel.frame`, `Ocean.observe`, Three r174 `PerspectiveCamera` matrices and an independent pinhole are exercised on CPU. At 30 Hz the filtered replay samples the managed HUD every second tick unless cooling and supplies Flight one current packet per tick, zero delivery delay. These are controlled cadences, not live latency measurements. The original strict suite additionally uses its own managed tools and blank offline SwiftShader pages. No Unity launch, native player, game server, connection, user save, GPU frame or rendered screenshot is claimed.
