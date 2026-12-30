# Chain of command · offline rules replay

From `D:/space pirates`: `python -B Tests/ChainOfCommand/run.py`. Append exact case names to narrow the run, e.g. `python -B Tests/ChainOfCommand/run.py withdraw held-colours`.

The runner builds .NET 8 against current Simulation and Session (except socket bootstrap `Direct.cs`). It isolates temporary files, caches, compiler products and CLI home in `Evidence/ChainOfCommand/run-*/`, clears package sources, and compares two separate process runs and before/after source fingerprints. Exit 0 = all assertions passed; 1 = a reproduced discrepancy; 2 = build, selection, setup, source-drift or replay error. No saves, network, client builds or game launches. These are scripted human roles, not human-subject measurements.

- `journey` follows one original captain and ship from three to twelve human berths. Two failed crossings, a wounded officer, a repair robot, salvage, ten actual iron round trips, forced recall from the factor, one new cutter per leg, individual receipts and an empty redock.
- `officer-cut` starts and finishes an entire cut between a failed boarding and the captain’s return. `withdraw` and `held-colours` instead lose the **defending** captain and compare early withdrawal to a full surrender timeout. Both check actual steering and braking afterward.
- `wounded-watch` / `fallen-watch` replace injured, unreserved hired crew. A wounded officer carries out repairs and a new hand serves as lookout. No disconnect or reserved-player turnover.
- `ambushes` / `rematch` use an in-memory session and shared Crew panel per player, 30 Hz simulation and 10 Hz snapshots. `t:R1` is a declaration; `t:1>0=208.0` means officer 1 hit the captain at tick t, leaving 208 HP. Players 1/2 are officers; 3 is a deckhand. Controls use stocked gear, no heals or cooldown edits. Crewmates not assigned a combat role stay below. Results depend on reaction time and accuracy, not a compulsory team-size rule.

`BoardBalance` already covers attack-party composition against other ships. `Succession` covers takeover, rank turnover, prize commands and reconnects. Here the focus is work and pay during ordinary command interruptions, sustained wounds, delayed terms and counterfire timing at home. All damage, navigation, wallets, ranks, clocks and NPC decisions come from the linked rules.
