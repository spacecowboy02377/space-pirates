# 16 · Flight hull losses — Stage J

**Passed both loss paths and return to play. Three HUD discrepancies; no gameplay blocker.** One private Free sail match, two muted Lean clients, three hands each, ordinary inputs. Both clients agreed on each loss and salvage frame. No browser errors. The fresh saves directory stayed empty.

[Reproduce](../../Tests/Founder/README.md) · [Full match, controls and received events](run-2026-12-29T10-31-00-930Z-1yY98g/match.json) · [53 screenshots](run-2026-12-29T10-31-00-930Z-1yY98g/). Earlier run directories are incremental tests, not the acceptance run.

## What killed the ships

- **Hull split (Dusk).** Argo fired one hull cannon round. Dusk used `2 → R` once; sealing restored 100 kPa, not the 24 lost hull points. Four more hits took hull from 76 → 52 → 28 → [4, disabled](run-2026-12-29T10-31-00-930Z-1yY98g/split-hit4-rival.png) → 0. The fifth impact split the ship on frame 1391, still showing **66% reserve and 66 kPa**. [Dusk: Hull split](run-2026-12-29T10-31-00-930Z-1yY98g/split-loss-rival.png) · [Argo: Salvaged Secondhand Ghost](run-2026-12-29T10-31-00-930Z-1yY98g/split-loss-host.png).
- **One untouched hole (Argo).** Dusk fired once, frame 1629. Each open hole cost 0.83 percentage points of reserve and 1.55 kPa per second until clamped at zero. At [0 kPa](run-2026-12-29T10-31-00-930Z-1yY98g/air-zero-host.png), frame 3564, **46.44% reserve remained**. The ship lasted another 55.97 s. Reserve exhaustion, not vacuum or crew death, ended it on frame 5243 with **76% hull**. Counting the impact tick, that is 3,615 gas debits at 30 Hz, or **120.5 s**. [Argo: Air exhausted](run-2026-12-29T10-31-00-930Z-1yY98g/air-loss-host.png) · [Dusk: Salvaged Keelwing](run-2026-12-29T10-31-00-930Z-1yY98g/air-loss-rival.png).
- **Last hole after one repair (Dusk).** Argo hit twice, frames 5669 and 5781. One `R` sealed #85 at frame 6360, leaving [#90 open, 52% hull, 65% reserve, 35 kPa](run-2026-12-29T10-31-00-930Z-1yY98g/last-one-rival.png). No further shots or repairs. The last hole drained the rest in **2,343 ticks / 78.1 s**, ending on frame 8703 at [52% hull](run-2026-12-29T10-31-00-930Z-1yY98g/last-loss-rival.png). Both leaks charged through the seal tick: again 3,615 total hole-ticks. [Argo's view](run-2026-12-29T10-31-00-930Z-1yY98g/last-loss-host.png).

## Scoring, salvage and recovery

Salvage went to the hold, not directly to credits. Argo lost the first **26** before docking. Dusk recovered **32** from that loaded wreck and [banked it](run-2026-12-29T10-31-00-930Z-1yY98g/first-receipt-top-rival.png); the later loss did not erase it. Argo banked **26** from the last wreck. The observed shares match one quarter of wreck value plus onboard loot, rounded down after summing.

| Captain | Claims / salvages | Ships lost | Takedowns / downs | Final credits |
|---|---:|---:|---:|---:|
| [Argo](run-2026-12-29T10-31-00-930Z-1yY98g/final-receipt-host.png) | 2 / 2 | 1 | 0 / 0 | 276 |
| [Dusk](run-2026-12-29T10-31-00-930Z-1yY98g/final-receipt-rival.png) | 1 / 1 | 2 | 0 / 0 | 282 |

Each relaunch unlocked in about five seconds, kept the same crew and ranks, and issued a new ship with full hull, reserve and pressure, 70 rounds and 12 seconds of protection. Both captains docked, cast off and [Argo](run-2026-12-29T10-31-00-930Z-1yY98g/underway-host.png) and [Dusk](run-2026-12-29T10-31-00-930Z-1yY98g/underway-rival.png) sailed again.

## HUD findings

1. [Repair prompt](run-2026-12-29T10-31-00-930Z-1yY98g/air-edge-host.png) still says “R TO REPAIR” beside “Reserve <1s · Hull seal 19s · too late · try docking”.
2. [Two leaks](run-2026-12-29T10-31-00-930Z-1yY98g/last-two-rival.png): advice selected 2/2, but `R` started 1/2 (#85, frame 5820). The leak rows look alike.
3. [Reserve readouts](run-2026-12-29T10-31-00-930Z-1yY98g/split-recovered-rival.png) disagree by a point: 84% gauge versus 83% on H.

The loser saw the cause; the winner's “Salvaged” notice gave neither the cause nor the amount. The hold and voyage log confirmed the award.

## Offline verification

From `D:/space pirates`: `node Tests/Founder/verify.mjs run-2026-12-29T10-31-00-930Z-1yY98g` passed and flagged the three HUD discrepancies. `node --test Tests/Founder/controls.test.mjs` passed all 10 checks, including rejection of nine altered in-memory copies. No changes to the build or gameplay code.
