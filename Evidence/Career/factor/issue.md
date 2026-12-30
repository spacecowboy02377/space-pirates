# Stage-K · A Free sail captain can lock out ore contracts

**Impact: medium.** No ship upgrade is directly blocked. Ordinary cargo can still be sold, but the +175 cr contract slot is tied up until the player changes mode and captures a ship. The factor does not explain the workaround.

**Repro (red):** `python -B -X utf8 Tests/Career/factor.py new-factor-run` from project root. Tested on the isolated Stage-K player, not a later build.

| Action | Evidence in `trace.jsonl` |
|---|---|
| New 05, Free sail; O, G, walk forward and right | Line 18: all three buttons, including `quest:3`, are enabled at +175 cr each. |
| Click Take a prize. | Lines 19–20: the HUD says pending and lists no other quests. The player is the only ship. |
| Stop; launch a new player process; choose Free sail 05 again. | Lines 23–26: the saved contract is still 3 and the wallet is 250. |
| Return to the factor. | Lines 40–44: one ship, `Signed • Take a prize` is non-interactive. No replacement button; only Cast off. The dedicated test exits 1. |

**Player workaround:** leave and choose **Raid on the same design**. The pending job follows that design. Disable and board an enemy, accept the crew, return after the combat lock and dock. The live full replay validates that path.

**Small fix to consider, not applied:** At inspection `Unity/Assets/Scripts/Simulation/Population.cs:7–13` already defined `CanSignContract`. Use that predicate for acceptance in `Simulation/Exchange.cs:94` instead of `h.contract==0` and for the choices in `Session/Panels.cs:158–159`. Show a no-rivals hint and “Switch to Iron run / Gold run” only for an unearned, stranded prize. Make clear the bonus is for delivery, not switching. Do not clear earned progress or pay for an exchange. `factor.py` verifies a switched Iron contract persists at the original balance. No changes to shared files or Stage-K.
