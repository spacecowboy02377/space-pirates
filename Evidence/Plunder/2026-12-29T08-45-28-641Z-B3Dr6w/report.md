# Flight-03 · Plunder 21 — PASS

**29 December 2026 · 08:45:28 UTC** · Private Free sail · `http://127.0.0.1:39421/` · Match TCP 51601 · Chrome 159.0.8154.113, Lean, 960 × 540. Three independently controlled Playwright clients, two rival crews; unfilled berths were ordinary hired hands. No debug commands, state access, game clock changes, voice or audible output. No blocking bugs. Three UX findings: two medium, one low. No page, HTTP or console errors recorded.

[Four original frames side by side](proof.png) · [All input events, HUD samples and run details](match.json) · [Controls and rerun instructions](../../../Tests/Plunder/README.md)

## What changed hands

| Client | Start | After mining | After capture | After captain docked | After another dock |
|---|---:|---:|---:|---:|---:|
| Cobalt, Silk Knife captain (host) | 250 / 0 | 250 / 84 | 250 / 0 | 250 / 0 | 250 / 0 |
| Flint, Shearwater captain | 250 / 0 | 250 / 0 | 250 / 234 | 367 / 0 | 367 / 0 |
| Wren, Shearwater officer | 250 / 0 | 250 / 0 | 250 / 234 | 367 / 0 | 367 / 0 |

Each cell is **personal credits / ship hold**. The two 234 readings show one shared hold. The expected first capture adds 105 and the bounty choice adds 45 (Flight rules: `Simulation/Prize.cs`, `Reward` and `Capture`). That leaves exactly 84 of the observed 234 attributable to the shipment. The game did not display these as separate line items. The two human-controlled pirate seats each received 117; the defeated captain received nothing and kept existing credits. No contract or purchase was involved. Private credits are not a persistent solo save.

## Evidence trail

- [Ship manifest](01-chart-officer.png): Wren joined Flint's numbered ship #34. Cobalt was on #1. The captains both selected Iron · 2, starting at [137 m](01-chart-miner.png) and [161 m](01-chart-captain.png). The two Enter inputs were logged at the same millisecond. Both pilots engaged: [Silk Knife](02-race-miner.png), [Shearwater](02-race-captain.png). This was not an equal-distance speed trial.
- Cobalt pressed M 1,334 ms ahead of Flint. [Extraction in progress](03-contested-miner.png) and [denied competing claim](03-contested-captain.png). [Iron secured, 84 hold](04-loaded-miner.png); [Wren marked Silk Knife](04-loaded-officer.png). Flint fired only after loading, disabled the [drive at 56 m](05-disabled-captain.png), and [both raiders boarded](06-boarding-miner.png).
- All three clients fought with F. [Captain down](07-terms-miner.png), [terms](07-terms-captain.png), [Claim bounty result](08-prize-captain.png), [officer's copy](08-prize-officer.png), [loser's empty hold and rescue](08-prize-miner.png). No voluntary surrender. The prize was not assigned. Cobalt later had a new hull [#66](11-paid-miner.png).
- [Captain denied at 91 m with 26 s lockout](09-lockout-captain.png). At [78 m, Neutral port](10-refused-captain.png) the [officer was refused](10-refused-officer.png). The captain's O then paid [Flint](11-paid-captain.png) and [Wren](11-paid-officer.png). Immediately undocking and docking again gave [+0](12-redock-officer.png).

## UX findings at the same URL

| Severity | Reproduction and observation | Suggested change |
|---|---|---|
| Medium · contested mine | Attempt M on another ship's active cut. At 26 m and below 8 m/s, Shearwater still sees **Mine** and only “Stop within 54 m of an unclaimed deposit.” No specific occupied indicator. The miner also sees **Mine** during [recharge](04-loaded-miner.png). | Distinguish claimed, too fast, too far and recharging. Show the reason on the target and contextual action. |
| Medium · prize accounting | On [terms](07-terms-captain.png), “Accept their crew / FULL LOOT” versus “Claim bounty / EXECUTE” contains no estimate. On [capture](08-prize-captain.png) the 234 hold arrives without ore, prize or bounty amounts. The [defeated captain](08-prize-miner.png) sees rescue, not an explanation of the loss. | Give both sides a short receipt. Show cargo transferred separately from capture credit, bounty, and the eventual per-player cut. |
| Low · role feedback | Have the officer try O just before the captain succeeds. [Wren's HUD](11-paid-officer.png) simultaneously shows **Anchorage serviced**, **+117 cr**, the old “Captain at helm” refusal and **F Cast off**. | Clear obsolete denial messages on docking; hide or label captain-only actions for the officer. |

## Boundaries and cleanup

30 distinct PNGs across 12 stages, plus the unedited four-frame contact sheet. The manifest contains 44 timestamped input entries; setup choices are grouped. The ship HUD and PNG are sampled in sequence, not atomically. Both joins used `127.0.0.1`; the standard game TCP host listens on LAN interfaces as designed, unlike the loopback-only HTTP deck. No remote peers were used. Host ended the match through Esc; both peers returned to menu. The test closed its own packaged child, confirmed both assigned ports free, and the isolated saves directory remained empty. Not a Unity, public matchmaking, or persistence test.
