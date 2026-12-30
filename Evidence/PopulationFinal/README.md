# Population / factor handoff

**Live rules:** `Population.cs` exposes `World.CanSignContract(Hand, Ship, int)` and `World.HasPrizeOpponent(Ship)`; `Fleet.cs` replicates the hull's already-paid bit (`settled`), not the reconnect or patrol clocks. Free sail still has no raid spawning. A saved or newly signed unearned prize job can be exchanged for ore at the factor only if there is no fresh opponent. Signing ahead of a future arrival remains legal, as required by TradeAudit. A paid deserter is still a chart rival but cannot earn a second bounty. A fresh rescue counts even during temporary grace.

**Integration required:** `preview/proposed-integration.diff` is the exact Exchange / Panels hook tested in disposable compilation inputs, **not** a live edit. Replace the `quest` guard with `o.op=="quest"&&CanSignContract(h,s,item)`; remove the unused `booth` local. In `Trade` enumerate jobs 1–3 even on a signed ticket, emitting only `W.CanSignContract(H,S,i)` rows. `W.HasPrizeOpponent(S)` drives the “Await rival” label. Keep the existing accept body (sets job, resets progress, no payout). `red-remote` shows why both callers are needed.

**Evidence:** `cap/PopulationFinal.log` replays `red/cap.tsv` against the live simulation via the actual T selector. The ship #306 break added one rival to the four already present, never exceeded 12 hulls, and only the fresh rescue gave progress. `Tests/OpenWorld/Crews.cs` checks `RivalCount==1` instead of the change at `break`. In this fixture check the prior rival IDs plus the newly independent ship; do not delete other pilots or the replenished Raid patrol. `regressions/` contains live rules checks. `preview/` contains the isolated two-hook results: PopulationFinal and 34 TradeAudit cases passed; OpenWorld passed 22/23, the sole failure being that exact-total assertion. `Replay.log` matched all eight worlds. No existing tests or other owners' sources changed here.

**Rerun from project root** with Python `-B` and the offline, isolated .NET runner. Use `PopulationFinal rules` for the predicate, reservations, and reconnect tests; `PopulationFinal cap ../../red/cap.tsv` to inspect the recorded break; `PopulationFinal` after wiring both callers.

```python
from Tools.Regression.run import ROOT, run_case
folder = ROOT / 'Evidence/PopulationFinal/rerun'
folder.mkdir(exist_ok=True)
raise SystemExit(run_case('PopulationFinal', folder, 240)['exit_code'])
```
