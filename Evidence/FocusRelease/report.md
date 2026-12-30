# #121 · Hold the helm camera on target loss

[Private unified diff](focus.patch) · [Paired measurements and source hashes](comparison.json) · [Unpatched run](current.json) · [Original observation](../Breakup/report.md)

**62 checks, 34 failures before → 0 after.** Two repeatable runs per version, 291 paired camera samples per run. Angle is the change of the camera forward vector from `approach18` to `age9` (+0.3 s after loss). The archived Flight sample predates the current shoulder offset; the baseline below uses current sources on the same tape, not an assumed 146° threshold.

| Event · tick | Archived Flight | Flight before → patch | Managed before → patch |
|---|---:|---:|---:|
| Storm lance · 300 | 146.1182° | 150.5528° → 0.00008° | 150.5151° → 0.00008° |
| Air loss · 1406 | 146.1577° | 150.5970° → 0.00000° | 150.5750° → 0.00000° |

The old camera lost the wreck centre on the loss frame. With the patch the centre projects inside the 16:9 frame at every sampled point from `approach18` through `age12`; peak excursion <0.001°. Free orbit turned 0°. A control that redirected only a disposable copy of the visual pointer to #1 also removed the pan. Both real readouts continued #1 → #38 with gun focus 0. Projected centre is a geometry check, not an occlusion or pixel test.

## Integration

The two camera changes hold the last bearing in the observer's local axes only when Y was following a hull that is now split, suffocated or absent. Existing boom, zoom, clearance and damping still run. Deliberate turns move the view. Explicit selection, toggling focus or leaving the helm ends the hold. No dead hull, rig or world snapshot is retained.

Merge all three files together. `Session/Instruments.cs` exposes **presentation-only** `Readout.targetChoice`: the ID of an explicit selection or zero after automatic fallback. This distinguishes T or a chart click selecting the already highlighted replacement, even within the loss packet. It is independent of `confirmVolley` and carries no fire authority. The diff includes the existing FlagSignal presenter changes as context. No simulation, game order, save, network protocol, art or shared test edits. GNU patch with zero fuzz on private copies produced the same three source texts as the runner.

The original world and all pre-existing HUD fields hashed identically across the pair. The 191 control samples matched at eight decimal places. Cases include moving live focus, a deliberate ~150° cycle, same-ID T/chart, earlier docking and ID reuse, T on the loss update, N/P, Y off/on, both sight stations and parked sights, free drag and zoom, steering, a missing hull after relaunch, and ordering a volley and firing a lance at the real replacement. Archived Flight packets without the new field also pass the automatic-loss test; deliberate same-ID selection requires the matching presenter.

## Reproduce from `D:/space pirates`

- **Before merge:** `python -B Tests/FocusRelease/run.py` verifies the tape, applies the exact diff in memory, replays both versions and writes `comparison.json`. Exit 0 requires the reproduced baseline, unchanged gameplay/control digests and no patched failures. Hunk drift fails closed.
- **After merge:** `python -B Tests/FocusRelease/run.py --current` runs the tree as-is and writes `current.json`. Pre-merge exit 1 is the recorded red control; expect 0 after integration.

[Runner](../../Tests/FocusRelease/run.py) · [C# replay](../../Tests/FocusRelease/Replay.cs) · [Flight and assertions](../../Tests/FocusRelease/measure.mjs). Uses local .NET 8 Roslyn, Unity managed assemblies and the existing Three installation. Replays the archived observer snapshots through `GameSession`/`Instruments`, actual Flight `Ocean.snapshot`/`Vessel.frame`/`Ocean.observe`, and the actual managed `Draw` camera dispatch, `Pose`, `Tracked`, `DuelFrame`, `FrameCamera` and `GlobePose` with CPU substitutes at the native transform boundary. Also compiles the unchanged Sightline direct camera caller with warnings as errors. No Unity editor, GPU, browser, saves, services or package restore. This is a private CPU result, not an integrated player run.
