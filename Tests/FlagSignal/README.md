# FlagSignal — v4 flagship focus handoff

Run from the project root in Git Bash. .NET 8 and Node only; no Unity or network. Inputs are copied to `Evidence/FlagSignal/private-*` and removed on exit. SDK caches and build outputs stay in the same temporary directory. The unchanged `Tests/VolleyIntent` fixture supplies the hull matrix and paired launch comparison. Do not apply its historical `proposal.patch`.

- `bash Tests/FlagSignal/run.sh world` tests the current shared world without applying caller edits.
- `bash Tests/FlagSignal/run.sh red` reverses `Evidence/FlagSignal/world.diff` (and the caller patch if present) **in the disposable copy**. Expected exit 1 for reproduced behavior failures; inspect `red.log` for zero fixture errors.
- `bash Tests/FlagSignal/run.sh handoff` applies only `caller.patch` to a private copy, compiles and exercises the world and provisional callers, and checks the Flight web inputs.
- After the caller owner runs `git apply --check Tests/FlagSignal/caller.patch` and `git apply Tests/FlagSignal/caller.patch`, run `bash Tests/FlagSignal/run.sh integrated` to test the actual sources without applying any patch.

`native.mjs` isolates the real managed `Flight.Info`, `Flight.Press` and `CanvasHud` highlight/paint code with non-Unity event, trim, sound and save stand-ins. `keys.mjs` runs the Flight web HUD and handlers in Node against guest snapshots from the real managed fixture with a stub DOM and transport. Neither exercises a renderer. Tests use in-memory v4 packets, not live services. `world` and the full run overlap; do not sum them.
