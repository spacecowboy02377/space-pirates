# 59 · One reload per physical post

The [original strict reproductions](../PayAudit/cooldown.txt) fired 12 cannons through Port 1 in one frame, or 12 in 33 ticks through `Instruments` with intervening snapshots. Both now fire **one**. Frame 186 ends at 69 rounds, not 58. A 12-hand missile relay also produces one missile, leaving the exposed ship at 69 hull. Four separate bearing guns and all four lookouts can still fire in the same broadside.

## State and UI

- `ship.postReady` holds absolute ready frames on that hull, indexed by gun slot 0–7 or `8 + lookout slot` 0–3. A successful launch sets one entry, from the fired round, after the range, arc and final velocity checks. Rejections do not reserve a post or spend ammunition. No ticking or clearing of individual posts is needed.
- On the world **from the same snapshot**, `world.PostDelay(ship, hand)` returns seconds: the longer of personal recovery and that post's remaining time, or `ship.special` at the helm. `world.PostDelay(ship, room, slot)` gives physical time alone (including an empty station). Positive means reloading; zero does not guarantee line of fire or ammunition. Use `hand.delay` alone for duels. No wall clock or event-log inference.
- The original operator retains personal recovery, as required by PayAudit, BatteryDrill and BoardBalance. A replacement does **not** inherit it from the post. The last whole personal tick is snapped to `Dt` if float subtraction left a few extra microseconds. The pistol and blade still recover in 21 and 25 ticks. The original missile gunner's first legal cut is 184 ticks after the 20-tick landing.
- A captured hull keeps its clocks. A fresh voyage, replacement or rescue hull starts ready; individual respawn does not reset an existing hull. `Ledger` and disk data are unchanged. `Bolt.gunner` is host-only: launch and hit/deflection/miss receipts identify the original shooter even after relief. Shared manual trim is limited by vector magnitude before the final arc check.

## Verification

From the project root run `python -B Tests/MountLock/run.py MountLock` for the focused test, or `python -B Tests/MountLock/run.py` for all selected suites. The runner copies sources into disposable private build directories here, with package sources cleared. No game service, Unity editor, socket or player save is used. The focused test drives real `Instruments` and `GameSession` commands, checks authoritative denials and unchanged serialized state, and reads decoded crew and opponent snapshots. It does not inject damage, clocks, positions or projectiles.

[13-suite transcript](results.txt) · [Focused replay with explicit same-ID session reset](reset-replay.txt). Both include the tested simulation hashes.

| Check | Observed |
|---|---|
| PayAudit `--strict` | 32/32 passed, including rotation, relay, protection, range, magazine, docking and both relaunch orders. |
| BatteryDrill | 128 hull/post/round combinations and 48 mixed pairs. First legal shot: cannon 108, missile 204, repeater 33, solar laser 93 ticks. Lookout 33, lance 540. Zero same-frame bot→captain or captain→crew handoffs. |
| MountLock | Denied on the launch frame and final locked tick; open on expiry. Watch→human→human→watch at +0/108/312 ticks with live repair. Relief fought with pistol and blade; revived operator waited for the second missile. Reconnect, port service, reset, capture, rescue and relaunch verified. |
| WatchAudit and BoardBalance | `critical`, `priority`, `duel`: 40 hull/crew combinations each. BoardBalance 31/31. |
| Launch and receipt | Unit diagonal, asymmetric, axial and partial trim checked by actual bolt velocity for all four rounds, lance and lookout. Correct shooter, hit position and hull outcome on hit, shield or miss. Two legal overlapping flights at 457.9 m resolved to separate shooters. |
| ArcSafety / RigTrial | 512 accepted, 1,024 refused, zero escapes below .12 and zero charged refusals. 12 blocked lead solutions legally retried. RigTrial admitted 509.9 m, refused 510.1 m, and found 0/8 inward launches. |
| LongWire and Trials | 150 in-memory runs, 44,102 snapshots compared, 800 remote shots, 200 expected denials. 108,000-tick soak: 4,026 B average snapshot, 5,180 B worst in this run. |

BatteryDrill also reported three non-mount observations in this build: lookout `ARMED` text, unrelated ship countdown rounding and repeated marks evicting launch signals. None is used to decide readiness. The selected runs are not a claim that every historical fixture is compatible: WatchAudit `battery`, StationRace `MixedFight`, ImpactRead `Mixed(true)` and Salvos `Stress` rely on premature post reuse or bypassing personal delay. Those fixtures were not modified. The focused cases instead exercise real bot/human relief at expiry and legal overlapping shots.
