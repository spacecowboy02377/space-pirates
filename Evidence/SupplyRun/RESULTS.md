# SupplyRun — six-player private economy

**No duplicated or missing bank credits in eight completed voyages.** All six wallet balances, sale totals, contract counts, tick and guest delivery counts matched between the unmodified and private builds. Every empty redock added zero. The unmodified HUD lost a paid contract receipt after a fast relaunch and retained a stale cutter denial after a successful retry. It also reported only a salvage count, not the recovered amounts.

| Test | Shared `--itemise` | Private `--candidate --itemise` | Hold sale / personal jobs / combined wallet gain (cr) |
|---|---|---|---|
| `fast-port` | Missing receipt | Pass | 47 / 2 / 397 |
| `paced-port` | Pass | Pass | 47 / 2 / 397 |
| `harbour-port` | Missing receipt on one coalesced UI | Pass | 47 / 2 / 397 |
| `harbour-bounty` | Pass | Pass | 1,146 / 5 / 2,021 |
| `host-accept` | Pass | Pass | 1,101 / 5 / 1,976 |
| `harbour-split` | Optional breakdown missing | Pass | 434 / 4 / 1,134 |
| `harbour-retreat` | Stale denial | Pass | 269 / 3 / 794 |
| `host-retreat` | Stale denial | Pass | 269 / 3 / 794 |

These are separate matches, not a cumulative account. Per build: 36,705 authoritative ticks, 68,373 independent guest frame deliveries, 584 remote orders and 29 remote denials. The eight matches sold 3,360 cr from holds and paid 26 contracts at 175 cr (4,550 cr); net gain 7,910 cr. Each scenario reached its `FINAL` wallet check before its presentation verdict. Six live seats, duplicate names, no AI combatants. The two fleets use 02 and 05. The ordinary host is a player; the harbour is not. `BeginHarbour(false)` and `Begin(...raid=false)` avoid NPC raiders but do not disable opposing human crews.

## Why the numbers differ

- The merchant completes 60 s iron (299), 50 s gold (314), and a contested 30 s iron relay (170). The opponent already holds 40 s iron (213). Both crews sign different personal jobs at the actual factor. Two iron cuts advance a qualifying job twice but pay it only once. Stolen or salvaged ore does not itself fulfil an ore job.
- **Bounty:** 469 iron + 314 gold + 105 first prize + 45 bounty = 933 added to the opponent's 213. Three shares of 382. The rescued crew sells no goods; each completed personal contract still pays once. **Accept:** no 45 bounty. Three shares of 184 and three of 183, including the accepted sailors. **Split:** floor((469 + 105) / 4) = 143 cargo and floor(314 / 4) = 78 gold, not a combined 222. Add 213 and sell 434 for 145/145/144. The prize contract remains pending.
- **Retreat:** a real storm lance hits during a second cut. The fleeing crew retains only its 20 s gold haul (185). Its unfinished iron work cancels without cooldown or job progress. The challenger must cut a fresh 300 ticks for 84 iron. The port refuses a loaded ship within 99 m and again on the final combat tick. Every observed lock cleared after 961 simulation ticks (32 seconds plus one float boundary tick); only service after clearance moved money.

## Private fixes, not integrated

1. **Lost Voyage log receipt** — [baseline lines 9–21, 40–55](crew-shared/replay.txt). A guest relaunches a split crew at frame 1266; the ordinary host docks before frame 1269. Two wallets increase from 250 to 425 but show `Deliveries 0 · Pay 0 cr`, `Contracts 0`, and no second service. Waiting one broadcast is sufficient. The harbour reproduces it for one mate who paints only the last of the two frames; no packets were dropped. `Session/ShipLog.cs:55–59` processes signals only on an unchanged hull ID, then consumes the event cursor. After a previously observed loss, process the replacement's new signals with the old hold cleared. Keep appointment, capture, exile and casualty paths distinct. This repairs the record; **do not pay the player again**.
2. **Stale mining denial** — [baseline lines 118 and 137](crew-shared/replay.txt). Nine ticks (0.3 seconds) after denial, `Extract iron` and `Our crew cutting` coexist with `Already claimed by another crew` and an unchanged notice ID. `Session/GameSession.cs:133–155` does not track mining starts. Use the existing structured denial for a refused start, then clear it only when the same actor on the same hull is actually mining that deposit. The guest must not clear on send. An unrelated mate's refusal stays intact. This uses the current denial schema, not a new message type. Both corrections are in [candidate.patch](crew-private/candidate.patch).
3. **Optional salvage visibility** — [baseline line 110](crew-shared/replay.txt). The original panel says `Salvage 1` without explaining the 221 cr jump. [salvage.patch](crew-private/salvage.patch) adds `Salvage: Cargo 143 · Gold 78 cr` for a single unambiguous transfer after subtracting same-window cuts. Cargo includes partial prize credit and is not labelled iron. When one observer sees loss and sale together, report `Salvage · haul not itemised` instead of guessing. No change to rules, balances or payment events.

## Reproduce and integrate

From `D:/space pirates`:

```sh
python -B Tests/SupplyRun/run.py --itemise
python -B Tests/SupplyRun/run.py --candidate --itemise
```

The frozen inputs and harness hashes matched across both runs. Only the **copied** `Session/ShipLog.cs` and `Session/GameSession.cs` differ in the private build. Both diffs passed a read-only `git apply --no-index --check` on the matching source. Reconcile these hunks with any later edits; rerun **without `--candidate`** on integrated files. If not adopting the optional salvage row, also omit `--itemise`. Use a fresh `--proof NAME` to preserve another run. The program itself never writes to the shared tree. All checks use C# commands, compressed in-memory peer traffic and actual shared Trade/Voyage rows, not sockets, visual captures, disk persistence, Unity or a hosted service.

- [Unmodified replay](crew-shared/replay.txt) · [manifest](crew-shared/run.json) — build clean; 3/8 strict passes, 4 display regressions and 1 optional presentation gap.
- [Private replay](crew-private/replay.txt) · [manifest](crew-private/run.json) — build clean; 8/8 strict passes, unchanged terminal balances.
- [Per-seat final balances and counts](comparison.csv) · [harness and controls](../../Tests/SupplyRun/README.md). Earlier narrow red/green proofs are retained separately; use the paired `crew-*` runs for the matching-source comparison.
