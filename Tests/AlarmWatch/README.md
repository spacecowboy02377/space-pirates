# AlarmWatch — competing HUD states (43)

No production files changed. `priority.patch` is a proposed, unapplied Session-only diff. From the project root with the installed .NET 8 SDK, Git and Python:

```text
python -B Tests/AlarmWatch/run.py
python -B Tests/AlarmWatch/run.py --candidate
python -B Tests/AlarmWatch/run.py --candidate --suite Session
python -B Tests/AlarmWatch/run.py --candidate --suite BridgeDeck
python -B Tests/AlarmWatch/run.py --candidate --suite Triage
python -B Tests/AlarmWatch/run.py --candidate --suite GunDirector
```

The default run tests **current source**, so a failure exits 1. `--candidate` applies the diff only to temporary copies of the same shared Simulation and Session files (except socket adapter `Direct.cs`). Run without that flag after integration. All builds, SDK home, source copies and temporary files live under `Evidence/AlarmWatch/` and are discarded. The saved UTF-8 reports record the original source fingerprint, optional patch fingerprint and exit status. NuGet sources and auditing are disabled. No game saves, external services, Unity or renderer required.

## Results on the recorded source

`baseline.txt`: 37 failing checks across 11 scenarios (repeated panel and tick probes count separately, not 37 distinct bugs). `candidate.txt`: 92/92 passed. All four adjacent suites exited 0 in the same isolated harness. Compare the source hashes before comparing reports.

- `Instruments.Context` overwrote active terms, boarding and suit warnings with routing/deployment text. `Telemetry.Advice` returned before calculating reserve or refill advice during terms. At frame 3267 this left only “Deploying” despite 30 s to decide and just 11 s of reserve. The candidate keeps both clocks through deployment, autonomous work and the final pre-loss tick. Progress stays in `activity`.
- A mate can hold a surrender while the captain is cutting ore or aiming elsewhere. The proposal surfaces the deadline and puts pending review links in expiry order in Crew, without changing the captain's target or firing a decision. Actual shots aimed at the player's vessel, not the combat cooldown or outbound fire, drive the incoming warning. When hazards coincide, advice combines suit escape, reserve, HP and shot status.
- The defender gets surrender only with live boarders and a disabled ship, before routine actions. A down captain keeps recovery and any running clocks, not fake fire/award actions. The checks cover 13/12 berths, voluntary withdrawal over an in-memory snapshot link, simultaneous offers, late input, payout, rescue, both losses and relaunch.

The fixtures position opponents/deposits and disable the automated watch for repeatable player orders. They use `World.Hit`, commanded attacks, actual extraction/docking, crew orders and 30 Hz ticks, not fabricated HUD objects or hand-assigned emergency clocks. They evaluate shared `Instruments.View()` and dispatch real `Press`/`Input` actions; they do not test pixels, layout or mentor copy.
