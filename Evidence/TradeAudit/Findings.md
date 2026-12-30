# Trade audit — regression baseline

**34 cases: 24 passed, 10 failed, 0 harness errors.** Both full runs matched. The build had no warnings or errors. `run.txt` contains actual output; `sources.sha256` identifies the linked production and test sources. No runtime fixes were applied.

```bash
cd 'D:/space pirates/Tests/TradeAudit'   # local global.json selects installed SDK 8; package sources cleared
DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1 dotnet run -c Release
# After building, select cases, for example:
dotnet run -c Release --no-build --no-restore -- bounty-renews-port-lock empty-bot-escort-can-rearm-at-port
```

`-- --list` lists names. Exit 1 means a regression assertion failed; 2 means setup/runtime error. Source references below are relative to `Unity/Assets/Scripts/Simulation` unless marked `Session`.

## Reproductions and minimal changes

| Case | Observed | Cause → change |
|---|---|---|
| `bounty-renews-port-lock` | Disable with lance, board, wait 33 s in the cabin, then yield → execute. The attacker docked **on the execution tick** and banked 150 (250 → 400). | `Prize.cs:33–36,47–49,151–175`: boarding starts the clock but successful settlement never refreshes it. Reset the attacking hull's 32 s lock when the hostile settlement succeeds, not on rejected requests. |
| `boarding-ends-port-immunity` | Cast off beside a disabled rival and board immediately. The attacking hull retained **6 s** of immunity. A nearby lookout could fire only after grace expired. | `Prize.cs:33–36` sets combat but omits the `protection=0` used by `Guns.cs:68`. Clear launch protection on successful hostile boarding or forbid it during grace. |
| `empty-bot-escort-can-rearm-at-port` | Order the escort to the seam, spend its last round, then order Anchorage. After 90 s: 77.2 m, no combat, order cleared, **0/70 ammo**. An independent bot refilled. | `Watch.cs:137–149` returns for fleet captains before service; `Navigation.cs:107` clears the port order before combat may expire. Retain a pending port-service intent for a bot ordered home, retry guarded `Dock` when safe, cast off and clear once. Cancel on a new order. |
| `salvage-is-not-a-prize` | Sign “Take a prize”; five cannon hits split a trader without boarding. Docking paid **201**: 26 salvage plus the 175 prize bonus. | `Prize.cs:124–138` credits quest 3 for every first defeat. Gate only that progress on `boarded`; keep quarter salvage. If kills are intended, rename the contract (`Session/Instruments.cs:27`). |
| `mining-deadlines` | All five 60 s nodes took **1,801 ticks**, not 1,800. At tick 1,800 the accumulated value was 59.999428. Other durations were exact. | `Exchange.cs:69–73` accumulates float `Dt`; tolerance is insufficient. Count integer active ticks, derive display seconds and reset the tick count on interruption/settlement. |

## Rules to confirm and UI feedback

These red tests express specific policy/UX expectations rather than failures of existing wallet or rank validation.

- `fresh-berth-shipwright-funding`: eight fresh admissions, one guest at a time, spent **1,385** starter credits and maxed all four shared fittings without leaving port. Host kept 250. `Session/GameSession.cs:69–85`, `Fleet.cs:30,67–75`, `Exchange.cs:36–39`: each new hand gets cash; fittings outlive the buyer. Limit starter funding for shared refits per hull, or require earned funds from fresh port joiners. Do not identify players by display name.
- `spotter-cannot-instantly-dock`: a lookout marked a target for 14 s and docked on that tick. `Guns.cs:46` records only the mark. If spotting is hostile, lock the spotter and clear its grace on success.
- `flagship-cannot-dock-behind-escort-fire`: only the escort fired on a flagship focus order. It and the target were locked for 32 s; the commander docked immediately. `Watch.cs:137–139`, `Guns.cs:68`: if directed fire counts, lock the commander when the ordered escort actually fires, not on mere selection.
- `dock-explains-missing-away-team`: a captain at the helm, 89.1 m away, was correctly blocked but told to get within 99 m. Mirror the inbound/outgoing boarding checks in `Exchange.cs:43` in `Session/Explain.cs:13` and say who must return.
- `armourer-discloses-rank-gate`: the deckhand sees a live 120-credit officer sidearm button. `Session/Panels.cs:114–117` should hide or label it rank-locked, matching `Exchange.cs:37`. The server correctly refuses without charging.

## Controls and scope

- All 64 contested races and 32 two-ship rendezvous passed. A real lance arriving on the completion tick canceled extraction (26 salvage, no cooldown); one tick later, salvage was 47 and the node cooled. Split, suffocation, miner death, movement, station changes, disconnect, disabled drive and cancellation did not transfer unfinished work.
- All three stalls, both ore quests, capture/bounty transfers, human shares, gear ownership, tier limits, normal gunfire locks, incoming/outgoing boarding exclusions and in-memory guest authority passed. A rescued miner returning empty after losing 84 iron still received 175 for the completed cut; the pirate banked the ore. This is extraction credit, not proof of delivery (`Exchange.cs:58,72`). Require delivery only if that is the intended contract.
- Tests use `World.Act/Step`, actual projectile impacts, targeted `Hit`/placement fixtures, in-memory `GameSession` traffic and the offline `Playtest/Host/Bridge.cs` JSON dispatcher. The Flight case used and removed a unique directory inside the test output: 10 credits after shopping, 84 ore, 269 after restart. No in-space checkpoint or cross-design bleed. No player saves, Unity launch, sockets or shared builds.
