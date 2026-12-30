# VolleyIntent · offline replay

From `D:/space pirates` in Git Bash:

```sh
bash Tests/VolleyIntent/run.sh
```

Use installed .NET 8 and Git Bash tools only. The runner compiles the current shared rules in two isolated copies; `proposal.patch` touches the **disposable comparison copy only**. No editor, server, disk save or socket. NuGet sources are cleared. SDK caches, copied sources and separate `--artifacts-path` roots live in a temporary folder inside `Evidence/VolleyIntent`. Source hashes are checked before recording. Logs from the fixture must match across two separate processes per version.

`Fixture.cs` maps F through the shared readout and cross-checks the Gunnery F row and locked section. Each new flagship battery event must match an ammo decrement, a real hired gunner and a unique `Bolt`. `Orders.cs` covers command timing, target loss and motion; `Capture.cs` uses a real lance, boarding, yield, terms and appointment. Its guidance check separates wind drift from homing. Guest tests deliver real serialized commands and snapshots by synchronous callbacks in memory. No `Hit` calls, forged shots, forced allegiance or jumps in time.

`Results.cs` checks the paired case matrix and preserves launch traces on passing controls. WatchFix's existing focus/relay checks run as regression guards, not new cases. As in `Tests/WatchFix/check.py`, `watch-adapter.patch` binds the old appointment row to the selected hand and prize in a temporary test helper. No sibling project output is used.

See `Evidence/VolleyIntent/REPORT.md`, `summary.txt`, `inputs.sha256`, `base.jsonl` and `proposal.jsonl`. A baseline assertion exit of 1 is expected on the investigated source. Setup errors, non-determinism, changed control launches or failing comparison cases stop the run.
