# StationRace · crew handoffs (49)

From the project root, with Python 3.10+ and the installed .NET 8 SDK:

```text
python -B Tests/StationRace/run.py
python -B Tests/StationRace/run.py --candidate
python -B Tests/StationRace/run.py --case mixed-fight
```

The default run tests the linked game **as is**. A failed assertion is exit 1, not an expected-failure pass. `--case` takes the exact case name printed by the suite and does not replace full logs. The opt-in candidate uses local `git apply --no-index` only against four disposable copies in `Evidence/StationRace/.work/candidate/overlay`; it neither patches the game tree nor needs a repository. No package sources, server, transport, Unity runtime, saves or installed package edits. The runner pins itself and child processes to one CPU and the executable verifies affinity. Use the runner rather than `dotnet run` so the SDK, temporary files and build products remain isolated.

`StationRace.csproj` links the real Simulation and Session source sets apart from socket bootstrap `Direct.cs`. The harness creates in-memory `GameSession`s, sends actual serialized orders from `Instruments.Press` / `GameSession.Input`, and advances only by `GameSession.Tick`. A submitted remote input is **not** a grant: checks use denials, host state, subsequent decoded frames and `Instruments.View` rows. Simultaneous means commands based on the same published frame, applied in controlled receive orders with no intervening tick. No parallel calls into the single-threaded world, direct seat assignments, damage injection or cooldown resets.

- `mixed-fight`: counterfire, voluntary E handoff, captain loss during installation, promotion, occupied-watch return, competing installers, AI seal and human skin repair on each hull.
- `full-watch`: twelve humans temporarily leave no one steering. Fire eight batteries and four lookout guns in the same frame, verify independent projectile origins and replicated magazine, deny a saturated rotation, release and rotate all posts, resume steering.
- `same-frame`, `three-way`, `release-order`, `overlap`: all posts, both E arrival orders, every permutation of three claimants with existing assignments, claim before/after release, stale snapshot rejection and both overlapping aft pads.
- `quick-entry`, `cycle`, `occupied-E`, `occupied-panel`, `stale-exit`, `late-repair`: player-facing contention and stale-input regressions. See [the evidence report](../../Evidence/StationRace/Report.md).

`linked.log` and `candidate.log` track the latest full runs. `red.log` preserves the original complete failing run; `first-red.log` is the earlier six-case discovery run. The `.work` directory is disposable. All IDs are read from the session; reconnect tickets are never logged.
