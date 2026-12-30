# Repel • AI-led boarding defence (70)

**Recommend [this one-hunk Watch.cs proposal](../../Tests/Repel/repel.patch).** It changes only `Skipper` while disabled: 9 added lines, 2 removed. No production edits. A passive deckhand took **8/16** healthy four-hand ships before, **0/16** after (every attacker × defender design). The captain now fights, the repairer keeps working and an alert solo captain can still claim every design. This is a deterministic comparison, not a win-rate estimate.

## What happened and why

The original [BoardBalance replay](frozen/BoardBalance.txt) matched all 31 recorded rows. Launch slots are 52.50 m apart. A real 42-point drive hit leaves 100 hull, 100 reserve and no leaks. The player boards at frame 15. Coordinates below are local X/Z metres on the weather deck; times are from the board order at 30 Hz.

- Landing `(0,4)` to helm `(0,-10)` is 14 m. `Fleet.Step` dispatches watches every sixth frame **before** movement. At frame 18 the skipper goes to `(-1.55,1.35)`, **3.07 m** from the arrival point, at 240 HP with no cooldown. It is a valid guard position, not a range failure. A human defender walked to the same spot via commands and hit immediately. Both actors are on layer 1; `Boarding` and `Deck` being different rooms doesn't block them.
- `Watches` excludes rank 2 from `Defend`. The old `Skipper` branch (`Watch.cs:144–154` in the initial freeze) never calls `Strike`. Its 84-tick timer tests `hull<55 || air<50 || design==5 || design==24`. Neither skipper HP nor aggression enters that expression. It's not an ammo, damage, collision or animation defect.
- One officer has fired a battery and is routing to the drive; the other shoots for 32 and the pursuing hand cuts for 43 at +63t. The passive hand still has **45/120**. At +87t (2.90 s), Silk Knife and Secondhand Ghost surrender to mere presence. The hand can't settle, but their captain back at the helm accepts for 105 cargo and one claim without a single strike by the attackers. Keelwing and Shearwater hold: the guards down the hand at +117t. A passive **captain** still has 90 HP at the original Shearwater +126t sample. Six or more defenders can eliminate the passive hand before the old timer; the exploit also reproduced with crews of three and five.

## Minimal correction and balance

Record first contact in the existing, host-only skipper clock. Keep the 84-tick morale gate and the genuine hull/air emergency tests. Only the two more cautious designs also yield for a wounded skipper, at **half HP or below**, not a scratch. Halfway through each window the skipper tries the existing cutlass attack on a living, opposed boarder on the same layer, falling back to the existing sidearm if out of reach. No free damage, aim bonus, new timer, weapon rule, stat change, pursuit teleport or special solo exception. The skipper holds the deck; the hand pursues. When the next watch finds no boarders, the existing reset returns the skipper to the helm. A new boarding then starts a fresh response window; this isn't an anti-reboarding lockout.

| Command test | Result with the proposal |
|---|---|
| Passive hand, officer, captain vs four | Captain cuts at +45t for 66.65. Repelled at +63, +117, +129t respectively, all four designs. First counter +43…48t across the six watch phases. |
| Two vs three captain sidearm hits, then wait | 140.80 HP: all hold. 91.20 HP: only 05/24 offer terms (+87t), 02/10 repel. |
| Active cutlass and coordinated pair | Lone hand loses after three cuts, defender 111 HP. A single officer forces 05/24 to terms at 68 HP but dies against 02/10, leaving 25 HP. Two officers spreading and focusing pistols beat every captain at +69t, first officer surviving at 18.35 HP. |
| Run to bow, then withdraw | At +45t the skipper shoots at 10.96 m; the hand runs from aft and lands a 4.16 m cut at +81t. On withdrawal guns re-man and the skipper returns. Drive restored +576t, captain suit 27.27→30 s. |
| Split decks | Guards follow the first invader below. The skipper doesn't hit through a bulkhead, but does cut the second, exposed officer. Withdrawal and a fresh landing reset the response. |
| Distress | Three real missiles (7 hull, 91.92 reserve) or a standby leak followed by drive loss (69 hull, 46.19 reserve) still produce terms with a full-HP skipper after a defence. |
| Empty magazine | An outgoing human expends 70 repeaters; another shot is denied. Disabled caretaker still fights at range with a **personal** sidearm, repairs at +577t, then resupplies at Anchorage at +1048t with 70 rounds and six flares. No invented ammunition. |

The tests check same-layer 3D hit positions before `Motion` and before `Fallen` returns a victim. Captain/officer/hand HP is 240/160/120. Stock blade: 66.65/43/43; pistol: 49.6/32/not available to a boarding hand. Blade/pistol recovery: 25/21 ticks. The manual control also checks friendly fire, truce, rank and acceptance authority. A downed **defending captain** grants terms on a boarder's finishing strike; a downed attacker returns home. `Prize.cs` rules are unchanged. Shared gunner recovery and the historical post-yield panel mismatch are separate from the watch decision.

## Solo viability and the cost of waiting

These are actual in-memory Raid launches with stock gear, no world edits. From the normal 160.518 m encounter, neutral lance, course, board, first F after 13 ticks then every 23, all four starters took the bounty (205 cargo) and appointed an AI skipper. The separate close drill uses the pilot, brakes and throttle to reach ~65 m before firing. On this angle, neutral 10→24 clipped Stern in both versions; all four close shots therefore use the **same −0.08 vertical player trim**. The cross-design 52.50 m variants use −0.08 horizontal trim for the three additional flagships; the original 02 reproduction is neutral. No ballistics edits.

| Raid | Lance m | B refused after hit m | B succeeds m | F shots, every 22t | HP / cargo after fight |
|---|---:|---:|---:|---:|---:|
| 02→05 | 65.031 | 64.707 | 61.97 | 5 | 98.35 / 160 |
| 05→10 | 64.972 | 64.623 | 61.67 | 5 | 98.35 / 160 |
| 10→24 | 65.010 | 64.731 | 61.71 | 4 | 98.35 / 160 |
| 24→02 | 65.007 | 64.704 | 61.41 | 5 | 98.35 / 160 |

**Trade-off:** in 60 fixed stationary combinations (0/15/30/45/60 ticks before first shot × 22/25/30 ticks between shots × four starts), captures drop from 58 to 37. Firing every 22 ticks with a 15-tick delay still wins all four. At one shot per second, standing still loses to 02/10 even from immediate first fire. Running to the bow while firing at the same one-second pace wins all four; the tougher two leave 51.40 player HP. Position and tempo now matter.

## Evidence and handoff

- [Original](frozen/Repel.txt) → [proposal](proposal/Repel.txt) and [second freeze with emergency changes](joint/Repel.txt) → [combined](combined/Repel.txt): 16→144 of 144 policy rows passed, zero setup/invariant errors. The 128 red rows are repeated variants that require a response, not 128 distinct defects. Both comparisons gave identical respective traces; each audit also replayed byte-for-byte in separate processes. Each directory has source SHA-256s and suite output. [Replay and checks](../../Tests/Repel/README.md).
- [FirstWatch](combined/FirstWatch.txt) 14 checks, [Simulation](combined/SimulationTests.txt) 31, [Session](combined/SessionTests.txt) 18, [Trials](combined/Trials.txt) four full-orbit and prize drills plus 108,000 ticks / 60 simulated minutes passed in every lane. Each pair matched aside from soak wall time.
- **Do not expect old BoardBalance to go fully green after adoption.** [29/31](combined/BoardBalance.txt) pass; only `watch-yield` and `watch-hand` explicitly require the old outcome. Replace those expectations when integrating: an unhurt 05 still drifting with a live boarding captain at +126t, or a fallen hand at +63t, no claims; separately test a hurt 05 offering terms. `watch-hold` still passes with one skipper strike and 23.35 attacker HP instead of zero and 90. All 28 non-watch rows match within each pair. No sibling tests changed here.

`git apply --check Tests/Repel/repel.patch` also succeeded against the later emergency-watch source. The isolated diff remains unapplied. No server, native client, saves or external assets were used.
