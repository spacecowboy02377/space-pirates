# WatchAudit — offline shared rules

Run from `D:/space pirates` with the installed .NET 8 SDK, Python and Git:

```sh
python -B Tests/WatchAudit/run.py duel priority battery
python -B Tests/WatchAudit/run.py pressure-walk pressure-control-walk
python -B Tests/WatchAudit/run.py --proposal pressure-walk pressure-control-walk
```

No filter runs all cases. Exit 1 means an assertion failed, **including on the stock rules**. A scenario marked `error` instead of `fail` means the setup or an invariant was not satisfied; the runner will not record those results. Use separate invocations for the paired recordings (the first is deliberately red on the audited build):

```sh
python -B Tests/WatchAudit/run.py --record --rules
python -B Tests/WatchAudit/run.py --record --rules --proposal
python -B Tests/WatchAudit/verify.py
```

`--record` replaces that lane's JSON/JSONL evidence only after a second process gives byte-identical audit output. `--rules` additionally compiles and executes unchanged Reach, Trials (including soak), Triage, Simulation, Session and ArcSafety sources in private outputs. Their stdout, including wall time from Trials, is separate from the deterministic trace. `verify.py` checks this specific red/green pair: hashes, coverage, matching inputs, pressure controls, passing-trace equality and sibling suite exits. It is not a requirement that future production builds stay red.

Each run copies shared Simulation and Session sources (not Direct) into a temporary directory under `Evidence/WatchAudit`. NuGet sources are local only, build servers disabled, caches/intermediates private. `--proposal` applies the three `.patch` files **only to the disposable copy**. No editor, client, device, save, server or transport is required. The existing session suites exchange messages in memory. The new audit itself drives `GameSession.Tick`, `Instruments.Press` and human `World.Act` orders; all wounds come from actual projectile impacts, not `Hit` or edited state.

`Battle.cs` covers live fire, battery takeover, critical hull and mixed queues; `Takeover.cs` covers crew transitions and the robot boundary; `Pressure.cs` covers renewal of combat during safe skin work; `FleetOrders.cs` boards a real raider, appoints a skipper, exercises orders and checks bolts after a hold. See `Evidence/WatchAudit/REPORT.md` for the observations and the policy trade-offs.
