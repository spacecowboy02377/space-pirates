# Navigation verification

From `D:/space pirates` with the .NET 8 SDK, run `python -B Tests/WorldSoak/run.py` and `python -B Tests/NavFix/run.py --regressions`. The latter runs each offline project in a private disposable build directory. Omit `--regressions` for the focused checks only. No changes to WorldSoak, no `--save`, no editor or game build.

## WorldSoak (02, 05, 10, 24)

- Reproduced the failures before editing. The controls-only 02 route (`--repro`) remained 2,623.93 m from Anchorage after 180 s. After the change it ended 72.68 m out with navigation released, stopped and able to dock.
- [WorldSoak.txt](WorldSoak.txt) is the navigation-only result: 4,832/4,836. The four remaining failures were the HUD offering a rejected course on recharging ore, not in-flight steering.
- [WorldSoak-integrated.txt](WorldSoak-integrated.txt) includes the separate HUD repair: 43/43 rules, 4,836/4,836 checks. Only the recharging-ore row changed between reports. The clock diagnostic is unchanged and is not a pass/fail rule.
- Exact opposition and 99% stop-band arrivals improved from 0/384 to 384/384. The 101% control stayed 256/256. Cardinal and near-pole approaches passed 256/256. Floor and ceiling speed, braking, contact and separation passed 32/32. There were 784 snapshot roundtrips in the post-fix matrix.

## Offline regressions: 8/8 suites, zero build warnings or errors

| Suite | Result |
|---|---|
| NavFix | 84/84 hull and axis trials: first-tick bearing, tangential speed, immediate reversal, coincident/oblique/pinned contacts in both orders, human and bot arrival, combat-delayed service and release by the watch |
| Simulation | 31 scenarios |
| Session | 18 checks |
| Trials | 4 laps, 4 drive/boarding drills and 108,000 ticks (60 simulated minutes) |
| PrizeAudit | 43/43 cases |
| PilotBook | 256 intact and 256 damaged legs; worst ETA errors 1.6 s and 2.7 s |
| FirstWatch | 14 checks |
| TradeAudit | 34/34 cases, including empty escort rearm at port |

`PilotBook` still has its independent manual-steering warning and ore exclusion at opposition. Its existing tests expect the ore exclusion. No advisory, contract, clock or cockpit code was changed by this navigation patch.
