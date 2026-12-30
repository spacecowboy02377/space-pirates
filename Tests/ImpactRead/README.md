# ImpactRead — offline CPU replay

From `D:/space pirates` (Python 3, Node 20, .NET 8 targeting pack/runtime and SDK, Git, project-cached `Tests/Wreckage/bin/Release/net8.0/UnityEngine.CoreModule.dll`):

```sh
python -B Tests/ImpactRead/run.py --baseline  # expected 2: uncorrected behavior
python -B Tests/ImpactRead/run.py             # before + temporary patched copy; expect 0
python -B Tests/ImpactRead/run.py --verify    # input hashes and both saved tapes
```

No installs or restore. Only `Evidence/ImpactRead` receives outputs. `impact.patch` is an unapplied proposal. The runner applies it exclusively to staged copies, not to the live tree. Changing input hashes abort publication. `--native` prints authoritative terminal diagnostics only.

`Fire.cs` forwards real in-memory GameSession packets at selected 3/6/9/15-tick intervals, delivering each selected packet twice. It changes initial separation in some fixtures, never inserts shots/events, resets a cooldown or fakes a dock. `Instruments.Press` drives the weapons, station handoff, screen, marks and service. Both views use the received World. Each renderer consumes the same snapshot twice, the second time with zero delta. The C# host retains the actual spent bolt to witness contact or expiry.

The runner executes the production native CPU batches, spark, HUD and sound-selection bodies, and Flight’s corresponding JS classes. `Native.cs` and `cpu.mjs` replace scene, DOM and playback endpoints; no game saves, editor, sockets, package access, device, rasterization or audio playback. Counts indicate emitted primitives and pre-mixer cue requests, **not** visibility after occlusion, font fit or audible doubles. `spectra` is a linear RGBA sample per atlas column, not a screenshot.

`report.json` → `before/after.cases.<name>.trace`: `columns` = gunner quads and `observerIris` = remote flash cards, ordered cannon / missile / repeater / laser / lance. `genericBursts` = [at launch, at contact] by client. The log shown is native; the Flight tape records its shorter retention. `mixed`, `switch`, `near-laser`, `twin-drive`, `ring-edge`, `late-shield` and `service` isolate the main edge cases. Failure lists count offending frame/client rows or shots, not unique defects.

The proposed patch keeps the shooter’s newer contact, suppressing only its adjacent wound burst. It leaves other signals and alarms intact and uses the existing `who` field, so update host and both views together. Human expiry adds a text-only `miss` to the shared 24-event window; this consumes a serial and can evict older events. No result is inferred from disappearing tracks. The comparison hashes physical state and cue requests, excluding allocation IDs on shots and wounds, not full-world byte equality. A fully evicted event cannot be reconstructed by this change.
