# Keel movement · integrated regression

[Integrated results](../../Evidence/KeelMove/integrated/report.md) · [Historical Stage-Q screenshots](../../Evidence/KeelMove/report.md) · [Original application diff](candidate.patch)

Run from `D:/space pirates` in Git Bash with the installed .NET 8 SDK, Python, Node and Playtest dependencies. No project builds, restore, editor, server, real sockets or user data.

```sh
python -B Tests/KeelMove/run.py                 # live sources, expect exit 0
python -B Tests/KeelMove/boundary.py            # both sign conventions, expect exit 0
python -B Tests/KeelMove/run.py --reverse keel  # expected exit 1: remove the keel X flip
python -B Tests/KeelMove/run.py --reverse cabin # expected exit 1: also flip normal cabin X
python -B Tests/KeelMove/run.py --reverse guest # expected exit 1: bypass remote conversion only
python -B Tests/KeelMove/verify.py              # check the evidence, not just exit codes
```

The replay and boundary runner use disposable source copies under `Evidence/KeelMove/integrated`. `current.json` is unmodified gameplay; each `reverse-*.json` deliberately changes one decision in the **private copy** of `GameSession`. The legacy `--patch` and `--suite` options are not part of the integrated check. Do not reapply `candidate.patch` to current production.

The copied KeyParity lab compiles with Roslyn directly. It runs `Flight.Update` with the managed keyboard fixture and the real `flight.js` handlers with `Bridge.Dispatch`/`Frame`, stepping separate authoritative worlds. Only the narrow contracts, mirrored `World.Hit` scenarios, camera probes and passive observations are linked in. `boundary.py` exercises the original AuthorityShift cases, reusable caller orders, station refusals, raw simulation motion and AI watch repairs using current and reversed keel input. Bot behavior must match under both conventions.

## What the regression measures

- **Movement and placement are separate.** Capture the host position after the input edge at zero elapsed time. Check signed ship axes, six ticks of displacement and screen direction. On release require immediate neutral axes and no movement. Only an overlapping cabin stop can move to a clear spot on the first idle tick, retaining the same interaction. The remaining idle ticks must stay planted.
- **Authority and display are separate.** Send the station change and D on one edge from an officer and a deckhand. Inspect the accepted host orders and movement while both guests still see the previous room. Compare two acknowledged camera frames in the new room. Never infer direction from absolute X or across a camera cut.
- **Clicks have consequences.** The H panel cases click the enabled EVA, cabin and specific wound rows through both UI handlers. Verify the correct repair ID, worker, handoff and full exterior hull restoration. Manual A/D then E must claim the same physical socket; R routing remains ship-local and can be interrupted by walking.

`Camera.cs.in` runs the extracted `OrbitalStage.FrameCamera` walking block, `DuelFrame` and local actor placement against an orthonormal pivot with Unity LookRotation axes. `lens.mjs` calls the production Three/Ocean camera with the actual `Ocean.snapshot` actor goal after interpolation settles. Both project the feet relative to a fixed point on the occupied surface, since the camera follows the player. Right and down are positive pixel directions; ship +X is starboard and +Z is bow. These are CPU projections and handler-level clicks, not native rendering or pointer hit testing.

## Archived proof

The original `before.json`, `after.json`, parity runs, boundary results, `visual.mjs` Stage-Q captures and `proof.py` crop sheet belong to the earlier source pair directly under `Evidence/KeelMove`. The integrated commands do not regenerate or overwrite them. To validate that pair without rebuilding its sheet:

```sh
python -B -c "import sys; sys.path.insert(0,'Tests/KeelMove'); from proof import verify; verify()"
```
