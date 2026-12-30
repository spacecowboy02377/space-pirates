# Offline game regressions

From the game root, run **`python -B Tools/Regression/run.py`** after changing shared game rules. Use `python3` if that is your Python 3 launcher. An absolute script path also works from another directory, including paths with spaces. Requires Python 3.11+ and an installed stable .NET **8 SDK** with its .NET 8 targeting pack/runtime; a runtime alone isn't enough. No pip, npm, external package feeds or local game server.

```text
python -B Tools/Regression/run.py                              # fast
python -B Tools/Regression/run.py --pvp --list                 # inspect the headless PvP plan
python -B Tools/Regression/run.py --pvp                        # standalone PvP, Windows/Linux
python -B Tools/Regression/run.py --pvp --only SeatIntent ReadyTiming
python -B Tools/Regression/run.py --deep --list                # inspect the plan without building
python -B Tools/Regression/run.py --deep                       # run the portable deep plan
python -B Tools/Regression/run.py --deep --only RoutePlan TradeAudit
python -B Tools/Regression/run.py --deep --only Reach --timeout 600
python -B Tools/Regression/run.py --deep --world-soak          # plus CPU-affinity stress, Windows/Linux
```

`--only` takes exact project names **from the selected tier**, not paths or arbitrary commands. It keeps plan order, runs duplicates once and rejects unknown names before starting. A subset is not evidence that the entire tier passed. `--timeout` limits each build or execution independently (default 300 seconds). The runner never retests a failure to turn it green.

## What runs

| Tier | Projects and arguments | Coverage |
| --- | --- | --- |
| Fast (default) | `Simulation`, `Session`, `Trials short` | Shared rules, in-memory host/crew authority, all four orbital laps and command-driven battle drills. `short` is a positional argument, not `--short`. |
| PvP, input and handovers | `SeatIntent`, `AuthorityShift` | Delayed guest actions, contested stations, stale orders, promotion, reconnect, new helm and captured-hull controls. In-memory sessions, not the TCP `HandoverFix` harness. |
| PvP, ownership | `PrizeFix`, `PrizeAudit`, `Succession` | Boarding and settlement, reward and appointment guards, mutiny and fleet command. These are the same full projects as deep, run once in this standalone plan. |
| PvP, fire timing | `ReadyTiming` | Four battery rounds, a lookout handover and a control using a different, unfired barrel. Checks pending and confirmed ammo, the guest's shared countdown, last-tick refusal, first legal shot and clearance of the old reload notice. |
| PvP, station races | `StationRace` | All linked contention, handoff and full-watch scenarios. Runs last with real single-CPU affinity on Windows/Linux. No candidate patch, archived inputs or sibling report writes. |
| Deep, core | `Simulation`, `Session`, `Trials` | Same drills, then seeded endurance with snapshot checks. The full trial replaces the short one; it simulates an hour, not an hour of wall time. |
| Deep, bridge | `BridgeDeck`, `NativeLedger`, `FirstWatch`, `Triage`, `ShipLog` | Onboarding, stations, repair priorities, disposable ledger recovery and crew readouts. |
| Deep, navigation | `PilotBook`, `BowClearance`, `NavFix`, `RoutePlan`, `RouteAdvice` | ETA, mining approaches, course changes and agreement between advice and executable orders. |
| Deep, geometry | `Geometry`, `Reach --mesh`, `GunDirector`, `ArcSafety`, `RigTrial` | Embedded fleet anchors and actual fleet mesh data, damage and repair reach, gun arcs, sail handling. Full mesh sweep can take minutes. No `--evidence`, `--write` or non-blocking `--survey`. |
| Deep, prizes and economy | `PrizeFix`, `PrizeAudit`, `Succession`, `MarketFix`, `Receipts`, `TradeAudit`, `ShopActions`, `ClaimRace` | Capture, handovers, contracts, transaction/claim rules, split receipts and persistence. Audit projects run all their cases with no filters. `TradeAudit` links the current `Playtest/Host/Bridge.cs` for offline JSON dispatch; a broken host dependency is a real build failure here, not a reason to skip the other audits. |
| Deep, availability | `OpenWorld all orders.tsv` | Long-horizon fleet, resource depletion, work availability and AI. The trace path is mandatory and private. If the aggregate aborts with `INVALID SETUP` (exit 2), the runner also probes `raid`, `fleet`, `cap`, `free`, `gold`, `ore`, `ai` separately using the same assembly. Their exits appear under `scenarios`; the aggregate remains failed. |
| Additional `--deep --world-soak` | `WorldSoak` | Full navigation stress, not just `--repro`. The existing harness asserts one logical CPU via OS affinity. Its `pin()` helper is applied to this command only, last, without calling its build or evidence writer. This platform-specific check is not part of the portable plan. |

`--pvp` and `--deep` are mutually exclusive; `--world-soak` still requires `--deep`. To run only the PvP projects **not already in deep**, use `python -B Tools/Regression/run.py --pvp --only SeatIntent AuthorityShift ReadyTiming StationRace`. On systems without Windows/Linux affinity, explicitly select a subset without `StationRace`; the full plan fails rather than silently skipping it.

PvP needs only Python and .NET. The two project files in `Tests/Regression` compile the original SeatIntent direct cases (`Probe.cs` and `Races.cs`) and a focused `ReadyTiming` replay using PayAudit's in-memory session helper. The latter checks `Instruments.View()` against real host orders, not pixels or the separate `ReadyLight` client audit. No browser, Node, KeyParity, frozen or patched comparison builds. StationRace's `Lab` is redirected into the disposable work directory; only its CPU pin helper is called from its Python script.

`MountLock` is not in the plan. Its lifecycle tests assume a guest can act on a respawn, station revision or new ship before the updated snapshot arrives. The runner neither patches those tests nor treats a failing exit as a pass.

## Reading a run

Each invocation creates `Evidence/Regression/<tier>-<UTC>-<unique>/`. The console shows progress, elapsed times, failure excerpts and the failed project names. `summary.json` gives the selected projects, actual arguments, pass/failure totals and one result per project: status, phase, child exit code, elapsed seconds, relative log path and diagnostics. Each `<project>.log` contains the command vectors, combined stdout/stderr and step exits. `FAIL` means the underlying child exited nonzero; `TIMEOUT` or `ERROR` also fails the suite. A build failure never launches a stale DLL. Execution continues to later projects.

- **0**: every selected project passed (or successful `--list`/help).
- **1**: one or more projects failed, timed out or could not start. Check `phase` before interpreting a failure as a game regression. For example, `OpenWorld` exit 1 is a failed availability check, but exit 2 is an invalid setup, not a completed sweep.
- **2**: invalid runner arguments. A child exit of 2 is preserved in its own result, not returned as a runner usage error.

Builds use the original `Tests/<name>/<name>.csproj` (or the two PvP projects above) in Release with the SDK selected by this directory's `global.json`, cleared NuGet sources, audit disabled, one MSBuild node, no shared compiler/build servers and a single logical processor advertised to .NET. CLI home, caches, temp files, `--artifacts-path` (including intermediates), DLLs, synthetic saves and trace files live under a per-project disposable directory inside the run. The runner launches those DLLs directly, not `dotnet run` against shared `bin`/`obj`. Children have closed input and captured output, with no new console window on Windows. No real captain data, publication, Unity/editor, browser, direct peers, network, native rendering or packaging checks. This is a rules/asset-data gate, not evidence of player performance or a release sign-off. The legacy `Tools/check_rules.py` workflow is independent.

Projects compile sequentially against the **live** tree. If shared sources are changing, rerun on a stable revision before citing a complete snapshot. For a new test, review its inputs, working directory, side effects, actual `Main` arguments and exit contract before adding it to the explicit plan. Do not glob all projects: neighbours can require live sockets, shared outputs or editor-only dependencies.

Runner self-tests: `python -B -m unittest discover -s Tests/Regression -v`. These use disposable .NET fixtures, including intentional compilation and runtime failures, to verify isolation, continuation, exit handling and the OpenWorld abort path. They do not certify the game.
