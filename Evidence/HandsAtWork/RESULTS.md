# Three hands, one hold

**Yes: the unmodified game can do it.** The issue is discoverability, not a lack of station or mining permissions. In a quiet run the officers have no extra production to unlock. Their useful choices are to cover the cut, stand watch, take a personal contract at port, or be ready for trouble. When a threat does arrive, the two posts have distinct and measurable jobs. There is no need to give everyone a helm or accelerate extraction.

## Route that keeps all three players paid

1. Launch **one** ship with crew **3**. The launching captain chooses the hull (tested 02 Keelwing, 05 Silk Knife, 10 Shearwater, 24 Secondhand Ghost). The others join the captain's ship, not separate ship launches. On the stand-alone harbour use the captain's HUD ship number; the playing-host shortcut only works with an actual host ship. Both guests take officer berths on the same design even when their own pending design selections differ.
2. **I** shows posts and occupants by ID. Put one officer on a battery (**4**) and one on lookout (**5**) or pick exact rows. In Free sail the captain uses **N**, **Enter**, **M** near the stopped ship. Each officer can use **Tab** to select the same rock and **M** to join without dismounting. One cutter is enough; overlap before leaving. Retargeting is safe, but pressing M again, changing post or giving movement input can release your own cutter. If the last one leaves, work resets. Stay within the tether.
3. In a raid the lookout can **F** mark and **L** intercept. A gunner can copy the captain's volley in **K → Match**, close K and fire with **Space** while still backing up the cutter. **R** routes to a breach; don't move during deployment. Defending and repairing take priority over mining advice.
4. For an escort, disable and close on a rival, have both officers **B** board, select the opposing captain in **J** and use **F** sidearms. The captain stays on the flagship, accepts surrender and appoints a living crew member through **J**. Choose the **accepted AI skipper** to keep all three human wallets attached to the miner. In the tested Keelwing raid this was B3 Polaris, commanding the captured #34 Silk Knife. The flagship can order it to the selected deposit, recall it by targeting the escort, then order it to Anchorage. A hostile, unclaimed rival is not commandable.
5. Captain **P**, then **O** in range and out of combat. Officers cannot dock the loaded ship. Read **J → Voyage log** for the individual receipt. With a contract, progress can accrue to a crew member who isn't the last cutter; the extra 175 credits are personal and only settle at port.

## Results of the actual input replays

| Check | Observed result |
|---|---|
| Clean start, no contract (`quiet`) | Gunner and lookout chose their posts before sailing. All three operated one cut, then the officers left it to the helm. Iron #2 completed in 300 ticks, 84 held, 28 per human at port, no refusals. |
| Six handoffs | Exact 10/20/30/40/50/60 s at 30 Hz. No payout a tick early, even with extra hands. Holds 84/185/170/213/314/299; one officer received their +175 contract and no empty redock paid twice. A stale click on a newly occupied post was refused; 5 skipped that human. |
| Under fire (`exposed`, `covered`) | Gunner's cannon hit #34's stern while backing up Gold #3. Same serialized incoming repeater at f660 in both replays. The lookout's L changed first-hit breach loss from **5.76 to 0** for one flare; the other run routed the gunner to deploy a robot. Both loaded 185 gold exactly at f843, 600 ticks after starting. No sale in these trials. |
| Captured AI skipper (`fleet`) | B3 closed on the ordered deposit, followed #1 after recall, then serviced and cleared Anchorage. Both officers stayed on #1 watching the escort. Miner held **244** (55 loot + 105 first capture + 84 iron), escort **0**. No lost client or refusal. Sale paid **82 / 81 / 81**, ending balances **332 / 331 / 331**. |
| Promoted human (`escort`) | Same boarding and haul. The promoted officer could not override a standing course; release restored piloting without breaking allegiance. Docking the empty escort did not sell the miner's hold. Sale paid **122 / 0 / 122**, ending balances **372 / 250 / 372**. Shares belong to the selling hull's human crew at settlement, not every fleet member. |

## Why change the HUD

| Current readout | [Private candidate](../../Tests/HandsAtWork/crew.patch) |
|---|---|
| New officers see Repairs / Refill suit and a hatch or walking hint; F1 still teaches the pilot's actions. I already correctly identifies owners. | Brief role and post orientation, helm destination, role-specific F1 entries. No added command or seat takeover. |
| A player with a contract can see a countdown in Trade or Chart. Someone watching a rival, ally or port has no persistent crew-cut meter. Trade says Mine deposit / Stop mining even when a colleague is cutting. | Live own-hull meter without changing the player's lock. Quiet posts get a safe reselect or M cue. U distinguishes backup from leaving the cut and shows cutter count / same speed. Warn the last hand before moving. Preserve local extraction, firing solution, repair/robot meter, boarding, EVA and priority warnings. |
| J on a locked escort gives ordinary officers no indication whether it has an order. The crew menu gives no warning about losing the original hull's share. | Read-only J line for the selected direct escort (Iron #2 → Follow us → Anchorage → No order in `fleet`). Note about pay while an appointable prize exists. No command, appointment or release rows for the officers. |
| Loaded unsigned watch sees a total in U, not who can sell. The docked lookout is still prompted to intercept. | Captain docks and crew shares; at berth, G for market and J for Voyage log instead of the invalid L prompt. |

Two denial messages remain generic by design of this **presentation-only** diff. Forcing L while docked reports “Intercept recharging” even with six flares. Trying to shoot the friendly escort at 30 m reports “Lookout guns • 110 m range” even though the sight correctly says Friendly hull. Neither does damage or spends supplies. If addressed later, distinguish docked and friendly cases in `Session/Explain.cs` (fire/flare) and review refusal-specific tests; this candidate keeps refusal packets byte-identical.

## Evidence and boundary

[Current transcript](crew-01/current.txt) (iron 13–63, reset/quiet 309–330, defence 331–350, human escort 351–369, AI fleet from 370) · [candidate](crew-01/candidate.txt) (iron 17–52, reset/quiet 223–237, defence 238–255, human escort 256–271, AI fleet from 272) · [run metadata and input hashes](crew-01/run.json) · [test notes](../../Tests/HandsAtWork/README.md).

The paired run returned **0** using .NET SDK 8.0.408. Each variant completed **12** replays, **18,516** host ticks, **15,639** received guest snapshots and **238** remote orders. All gameplay traces matched. Baseline exit 3 records **112 repeated missing-cue assertions, not 112 separate defects**; the patched copy returned 0 with none. ClaimRace, BridgeDeck, RoutePlan and Convoy all returned 0 in both copies. All 49 frozen inputs remained unchanged. Only `Session/Telemetry.cs` and `Session/Panels.cs` differed inside the candidate sandbox; the game tree is unpatched.

This is scripted, in-memory `GameSession.Send/Receive` coverage through `Instruments` and actual generated rows, not three observed people. No sockets, browser, native rendering, microphone, Unity Editor or live saves. The HUD observations identify missing information; real-player comprehension and screen fit remain unmeasured. Key maps were checked in `Playtest/src/flight.js:331` and `Unity/Assets/Scripts/Client/Flight.cs:252–256`. Both clients use the shared advice, tip, activity and choices. Authority references: `Simulation/Exchange.cs:66–82,121–139,147–205`, `Navigation.cs:30–39,87–108`, `Prize.cs:43–61`. The displayed messages originate in `Session/Instruments.cs`, `Telemetry.cs` and `Panels.cs`.

**Retest from `D:/space pirates`:** `python -B Tests/HandsAtWork/run.py --paired --neighbors --proof crew-02` (pick a fresh suffix on each run). After reviewing and integrating separately, use `python -B Tests/HandsAtWork/run.py --neighbors` to exercise current source without applying the diff again.
