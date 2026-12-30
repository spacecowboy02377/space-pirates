# Route advice — offline regression results

Run `python -B Tests/RouteAdvice/run.py` at project root. Add `RouteAdvice`, `RoutePlan`, `FirstWatch` or `PilotBook` to run selected suites. This runner uses installed .NET 8, cleared NuGet feeds, no build servers, private caches and per-suite artifacts under this folder. `inputs.sha256` records linked sources for the full run. No Unity, shared builds or save I/O.

- `Baseline.log`: reproduced 19 failures in the unmodified RoutePlan suite before the adviser changes (the antipode pilot fix was already present).
- `RouteAdvice.log`: 118 assertions pass. Includes two simultaneous crew contracts, active vs selected courses, crew claim and spent-lock transitions, a real lance shot on the edge of the mining berth after grace runs out, two scheduled seals straddling reserve exhaustion, and a combat lock that clears on the fatal tick. Output is limited to one 68-character line per adviser.
- `FirstWatch.log`: all checks pass. `PilotBook.log`: passed 64 opposite-side approaches, 256 intact legs and 256 damaged legs. Worst observed ETA errors respectively 1.5 s, 1.7 s and 2.4 s. The shared `World.Destination` supplies the ship-specific stopping distance.
- `RoutePlan.log`: 59/61 pass, no setup errors. The two remaining checks depend on files outside this workstream. All four projects built without warnings or errors.

## Integration handoff

1. `Session/Telemetry.cs` still calls the standalone three-argument report. Pass `r.locked` as the fourth argument so the chart sees a selection change even before the next simulation tick. In `ProposedWiring.log` a private compile-only copy under `build/Preview` changes that call alone, with unmodified RoutePlan checks. Result: 60/61. After changing just the lock, the chart now says `Iron #4 / ETA ~12s / tailwind / 30s cut` even with the mentor off, not `Mine now` at #2.
2. `Tests/RoutePlan/Traffic.cs`, `Contested`: N now correctly leaves contested #2 for available #33. The test waits for #2 to empty but checks `spent` on #33. Verify N chooses a free deposit, then call `b.Select(n.id)` before `v.Until(() => n.cool > 0)` to track the intended rival. The separate `ClaimedThenSpent` test in `Tests/RouteAdvice/Checks.cs` exercises both transitions and passes, including removal of the stale course button. No shared tests or controller files were edited.
