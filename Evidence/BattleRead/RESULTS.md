# On the same tick · duel readout

In the [04.1 frame](../Release041/Frames/Prize-Boarding.png) the gold nameplate reports 191 HP but the lower panel still says 240 HP and Ready. Neither damage nor reload timing was wrong. The world overlay used the latest snapshot, while the panel's periodic refresh could be up to 80 ms behind. A key press could refresh before its reply arrived.

In `Playtest/src/flight.js` a change to the opponent, duel line, own health, readiness or attack labels now requests an update before the next visible draw. Passive instruments remain throttled. No extra timer, draw loop, network message, simulation edit or delay to the world. The native UI does not use this JS timing path.

| Same stock four-hull drill | [04.1 release](run-rqzzw73j/report.json) | [BattleReadA](run-k2b4v4i0/report.json) |
|---|---:|---:|
| Visible draws | 4,305 | 4,223 |
| Duel draws | 1,481 | 1,479 |
| Opponent marker vs lower action bar mismatches | 145 | 0 |
| Stale self HP | 60 | 0 |
| Missing or stale duel cooldown | 620 | 0 |
| Obsolete or missing terms action | 48 | 0 |
| Duel text still visible after a duel | 17 | 0 |

These categories overlap and the two runs have independent wall-clock pacing. Both saw opponents at 240, 191, 141, 92 and 42 HP on **every** design. [Candidate capture](run-k2b4v4i0/shots/Prize-Boarding.png) · [Outcomes](run-k2b4v4i0/shots/Prize.json) · [Repeat](../../Tests/BattleRead/README.md). These are results for the staged build, not a retroactive change to the 04.1 ZIP. The two deterministic arrival-order tests failed before the fix and all twelve panel checks passed afterwards.
