# Battery Drill — shared rules only

From `D:/space pirates` with Python 3 and an installed .NET 8 SDK:

```text
python -B Tests/BatteryDrill/run.py
python -B Tests/BatteryDrill/run.py --strict
```

Both commands build offline, run twice, reject changing inputs or differing reports and replace only `Evidence/BatteryDrill/report.json`. `--once` is a debug pass and publishes nothing. Exit **1** means a broken invariant or harness failure; **2** in strict mode means gameplay discrepancies with intact invariants. The default reports those findings without requiring today's behavior to persist.

The runner stages the harness, CLI home, caches and outputs in a disposable directory inside the evidence folder. No external package sources, installs, network, editor, device bindings, saves or player builds. The shared `Simulation` and `Session` sources are linked, excluding `Direct`, `SoloSlot` and `VoyageFile`. Local `GameSession`s forward only the data they emit to each other in memory. All player decisions use `Input` or `Instruments.Press`; only host `Tick` advances play. No edited worlds, synthetic placements, timer resets or generated packets.

## Checks and thresholds

- Walk from the cabin to all eight posts on 02, 05, 10 and 24. Compare operator positions, readouts, launch signals and live bolts with `Art/Anchors/fleet.json` (≤1 mm). Check speed within 0.002 m/s, exact base damage, outward component ≥0.12. Fire counters cover audited home-crew attempts, not autonomous watch or incoming shots.
- All 128 hull × slot × round combinations: reject opposite beam and off-helm lance, debit exactly one round per gun or lookout shot, none for refusals or lance. At 30 Hz, first repeat must never be early, vary by slot or exceed nominal by more than one tick. Strict mode flags even one tick of drift. Arrays use cannon, missile, repeater, laser, then lance and lookout where applicable.
- Compare one fire edge with held movement, deliberate retries every tick, 32 same-tick host attempts and three per tick from local crew. The axes trial compares renewal every three ticks with 32 commands per tick; released inputs expire after 12 ticks. This tests gameplay orders, not physical key repeat.
- Twelve humans use eight guns and four lookout posts. Race both beams against the final rounds, repeat with mixed weapons, and verify real incoming fire, crew views, dry clicks, six shared screens and port service. Nominals: shield 108, rearm 180, mark 420, combat lock 960 ticks. The 110 m lookout gate is bracketed by sailing another ship through it. `lastDenied` indexes guns 0–7 and lookouts 8–11, in hull order.
- Compare a single operator and rotating operators on the same barrel, with and without an opposing screen. The relay test samples hull after 18 ticks. Mark-history probes compare the shooter's next snapshot after 1, 23, 24 and 32 identical marks in the shot's frame.

## Triage pointers

`Simulation/Guns.cs:64–91` charges a hand rather than a barrel and forces lookout rounds to repeater; `Session/Panels.cs:45` displays the selected battery round. `Session/Instruments.cs:129–133` retries the immediate next post, while `Simulation/Navigation.cs:64–69` protects human occupants. Countdown arithmetic is in `Simulation/Damage.cs:93` and `Simulation/Navigation.cs:102`. Each successful mark in `Simulation/Guns.cs:60–61` appends to the 24-signal history in `Simulation/Damage.cs:20–23`. The report distinguishes observations from invariants: whether a barrel should also lock is a game-design decision.
