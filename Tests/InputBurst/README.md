# InputBurst — offline Flight controls

From the game root, run `python -B Tests/InputBurst/run.py edges`, `... browser` and `... parity`. Use the installed .NET 8 SDK, Node, `Playtest/node_modules`, and for `browser`, Chrome (`GAME_BROWSER` overrides the executable) and Stage-J Flight assets. No install or server. Each run stages copies under `Evidence/InputBurst/work-*` and removes its private binaries and slots on exit.

- `edges` replays Flight handlers against the real Bridge via stdin with views deliberately delayed. The probe observes unexported axes and the tick lease. `browser` bundles the current client in memory, uses offline Chromium with intercepted resources, and sends its trusted-key packets through the same probe. No real socket or audio input.
- `parity` runs unmodified KeyParity and its inspector. `current.json` retains the full summary, source hashes, focused traces and unrelated failures. The wrapper gates controls, seats, trim, bursts, Options and related cases, not the unrelated guest/UI backlog.
- `clock`, `faults`, `voice`, `bank`, `focus` run unchanged FrameTime, ClockFix (memory-only faults), RadioWatch, StartFresh and FlightFocus. `focus` currently reports the two superseded packet/trim assertions; see the evidence report.

To hold other inputs constant while editing the two player files, stage a private snapshot **before** editing: `python -B -c "from Tests.InputBurst.run import OUT,stage; p=OUT/'frozen'; p.mkdir(parents=True); stage(p)"`. Run any suite with `--frozen` to use it (`parity.json` for parity). Keep only the results, not the disposable snapshot.
