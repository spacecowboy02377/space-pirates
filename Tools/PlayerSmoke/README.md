# Native Windows HDRP frame probe

Run from `D:/space pirates` with Python and Pillow. These are two different operations:

```text
python -B Tests/PlayerSmoke/check.py
```

Offline only. Compiles the regular player, opt-in probe and editor sources against the installed Unity 2022.3.57f1 managed modules, HDRP 14.0.11 package sources and cached dependencies. Runs managed contracts for the launch guards and the real local simulation, plus image, timing and failure checks. It does **not** run Unity, compile shaders or measure GPU performance.

```text
python -B Tools/PlayerSmoke/run.py --solar-player-smoke
```

Only after activating the Editor, on a Windows desktop with Windows x64 Mono build support and a D3D11 GPU. Use `--editor "C:/.../Editor/Unity.exe"` or set `UNITY_EDITOR` if needed. Keep the 1280×720 player window visible and unresized. Allow space for a fresh project import and build. The build timeout is two hours; the player timeout is five minutes.

The runner copies only `Assets`, `Packages` and `ProjectSettings` into a marked temporary workspace. `Solar.SmokePlayer.Build` runs the normal strict render checks **on the copy**, then builds only a new probe scene with a separate product identity and `SOLAR_PLAYER_SMOKE`. A regular player excludes the probe. There is no command-line hook on `Flight`, no ledger or preference access by the test, and no multiplayer, microphone, HUD or playtest client. The temporary project and executable are removed after execution. `Tests/PlayerSmoke/run-*/` retains logs and any captures; each run gets its own directory.

For each design (02, 05, 10, 24), a fresh local `GameSession` receives helm orders. `Instruments`, `LightRig` and `OrbitalStage` render the real fleet and environment at balanced quality. There is one 30 Hz simulation tick per render; this is a repeatable graphics workload, **not** a real-time gameplay or full UI benchmark. VSync and the frame cap are off for this process. The probe checks the HDRP end-camera callback each frame and a visible HDRP/Lit hull at both captures. It warms up for 48 frames, reads the backbuffer, settles for 16 more, measures 120 intervals, then captures again. PNG readback and encoding are outside the timed interval.

`frames/report.json` records raw end-of-frame wall intervals and positive, timestamp-deduplicated CPU/GPU timings returned asynchronously by Unity. These series are not aligned frame by frame. A successful run writes `summary.json` with elapsed-time FPS, nearest-rank p50/p95/p99 milliseconds, sample counts, device details and movement. The runner rejects missing evidence, renderer errors, unsupported hardware, fewer than 60 valid GPU/CPU pairs per hull, inactive motion, blank or magenta frames and frozen centre pixels. A nonzero exit or missing summary is not a pass. Check `Editor.log` or `Player.log` in the printed evidence directory before retrying.
