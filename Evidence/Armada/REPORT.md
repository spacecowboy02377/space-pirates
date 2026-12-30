# Armada · original TCP results

**Capacity and continued combat passed; one handover defect remains open.** `python -B Tests/Armada/run.py original` ran from `D:/space pirates`. See `original/index.json` (build inputs and exit codes), `cap.json`, `battle.json`, `mirror.json`, their raw `*.trace.json` and `handoff.json`. `python -B Tests/Armada/verify.py original --expect-open` checks the evidence, including the open result. Strict suite exit: 2.

| 26 s load per run | battle | mirror |
|---|---:|---:|
| Host Hz | 29.999 | 29.998 |
| Process CPU ms / one-core equivalent | 3796.875 / 14.603% | 3546.875 / 13.641% |
| Applied snapshot gap p50 / p95 / max ms | 99.286 / 109.042 / 135.043 | 99.298 / 108.284 / 131.538 |
| Host tick cost p95 / max ms | 0.694 / 3.126 | 0.481 / 1.742 |
| 60 Hz pump overruns / starts over one simulation tick late | 17 / 1 | 5 / 0 |

Each run: 12/12/8 humans, host + 31 remote seats. Both fresh and valid resume requests at capacity were explicitly refused while the third crew had room. No unexpected disconnect. All 8,038 periodic snapshots and 8,077 remote orders arrived; the 30 uninterrupted remote clients each applied 260 snapshots, moved 260 times and saw all 21 projectiles. Each vessel took seven hits and survived. Synthetic proximity delivered all 55,529 eligible callbacks (4,089 cross-ship), excluding 103,731 distant pairs. The promoted mate retained command; the fresh entrant fired; the former captain later returned as an officer. One reserved bot after the swap was not counted as human.

**Open: walking input can steer a newly promoted officer's ship.** Both battles recorded a move from client frame 300 (officer/cabin), applied at host frame 303 (captain/helm); throttle rose from 0 to 0.05655 by frame 306. `original/handoff.json` reproduces this with only three humans: all six queued or pre-notification D+W trials turned 5.672° and left 0.087 throttle after release, travelling 3.02 m. Delivery before promotion caused no motion; intentional input after notification matched the unintended turn. This is a timing/intent defect, not a failed 32-seat cap or authority theft. Reproduce independently with `python -B Tests/Armada/run.py fresh-name handoff`.

In `Unity/Assets/Scripts`, `Simulation/Watch.cs:43–60` promotes the officer and `Simulation/Prize.cs:68` clears existing axes. A later `Session/GameSession.cs:102–112` dispatches a move with no originating station on it. `Simulation/Navigation.cs:18–20,98,131–134` arms it for the current helm and integrates throttle. A neutral move stops additional acceleration, not existing throttle. No production edits.

Windows .NET 8.0.21, single-process IPv4 loopback only, private listener as in Flotilla, real Wire and Direct clients. CPU includes the harness and all peers, not rendering, physical audio or WAN. Earlier `first-load/` and `isolated/` are separate preflight records with different source hashes; the `original/` build inputs were stable through its runs.
