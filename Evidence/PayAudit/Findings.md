# Pay audit — one ship, human command crew

**No superlinear income in these routes.** Salvage was 26 cr per wreck, not per shot or gunner. Each completed matching contract added 175 cr **per signer**, separately from the hold. Four through twelve hands tied for first-shot-to-port time in the controlled broadside. No unattended bot, casualty or relaunch-order deduction was observed.

| Humans | Helm / batteries / lookouts | First shots: lance + battery + lookout | Split / dock, ticks | Wreck shares, roster order | Gold + contracts | Raid + contracts | Fitted hull value |
|---:|---:|---:|---:|---|---:|---:|---:|
| 3 | 1 / 2 / 0 | 1 + 2 + 0 | 118 / 1070 | 9, 9, 8 | 710 | 730 | 1140 |
| 4 | 1 / 3 / 0 | 1 + 3 + 0 | 9 / 961 | 7, 7, 6, 6 | 885 | 905 | 1275 |
| 6 | 1 / 5 / 0 | 1 + 4 + 0 | 9 / 961 | 5, 5, 4×4 | 1235 | 1255 | 1385 |
| 12 | 1 / 8 / 3 | 1 + 4 + 3 | 9 / 961 | 3, 3, 10×2 | 2285 | 2305 | 1385 |

* **Firing:** station loads fill the port side first, then starboard, then lookouts. Against a stationary port-side peer inside 110 m, four starboard guns could not bear. Vacating the helm for 8 batteries + 4 lookouts yielded 4 cannons + 4 repeaters, not 12 cannons. Tests also checked occupancy, rank, grace, focus, range, reload, combat lock, all 70 rounds and restock. Clock: 30 Hz, first shot through docking, excluding setup. Not a long-run PvP forecast.
* **Sales and purchases:** one 185 cr seam took 600 ticks regardless of stacking; all four gold trips took 1113 ticks including sailing and the settlement snapshot. The real AI raid paid 55 cargo + 105 prize + 45 bounty once, with 1137 ticks from lance to port. Gold-trip baskets include 290 cr of pre-trip fittings from the first fitter and captain. Six and twelve could fully refit in one run. These are feasible baskets, not optimal spending claims. Buyer-only deductions, reserved starter pay, gear/rank gates, caps, host/peer purses, Voyage log splits and empty redocks reconciled.
* **Eligibility:** nine hired hands took zero even when they fired all five rounds. Reversing the second and last sailor’s EVA deaths and docking between respawns did not change any vector. The captain could not dock dead; once revived, all eleven still-down humans received their shares. Relaunching via #1 or #12 preserved wallets, gear and the next split.

## Findings and minimal options (not applied)

1. **Mount reuse:** 12 hands fired one muzzle on frame 186. Even waiting for each station snapshot, the normal panel fired 12 cannons in 33 ticks (1.1 s), inside one 3.6 s reload. This consumed 12 rounds; the unshielded wreck still paid only 26 cr. `Simulation/Guns.cs:68–91` gates the hand, not the physical mount. If a battery must reload, retain hand delay and add a per-ship, per-post ready tick checked and set on successful launch. Keep lance cooldown separate.
2. **Rounding favors roster order:** two 185 cr sales gave the first five 32 each and the rest 30 each, including the sole miner. `Simulation/Exchange.cs:110–117` awards extras from the front every time. If fairness over repeated runs matters, rotate the first extra on nonempty sales and update `Session/ShipLog.cs:189–204` to validate that rotation; it currently expects a prefix.
3. **Relief is not a share:** returning before dock restored the original berth; returning after dock gave no retroactive cargo. A contract signed before disconnect still progressed under relief, paying 175 once on the next empty dock after return. If offline progress is unintended, exclude bots from new progress in `Exchange.cs:134` and the corresponding prize rule in `Prize.cs:134`; preserve existing progress.

## Reproduce from project root

```text
python -B Tests/PayAudit/run.py
python -B Tests/PayAudit/run.py --strict rotation relay
```

`results.txt`: 32/32 characterization cases passed; the two mount observations are reported, not treated as policy failures. `cooldown.txt`: both stricter one-reload-per-mount assertions failed (exit 1). Pass individual names such as `helm12`, `gold6` or `resume-after` to isolate a case. The runner uses installed .NET 8, no package feeds, disposable isolated build paths, in-memory GameSession packets and decoded snapshots. No editor, socket, service, player saves, direct state injection or production edits.
