# Insurrection · Stage-Q

**Both scenarios passed twice.** Four isolated Chrome 159.0.8154.113 contexts received separate, non-bot, non-relief player seats on Keelwing #34. Each run recorded 15 opposing-team hits, 17 checkpoints and 39 screenshots. The helm changed hands on death, not disconnect. No gameplay blocker or unauthorized command was observed. A camera problem remains visible in both runs.

| Stage-Q run | Offline proof | Iron · 2, start → underway → stopped | Stale hatch warning at first hit |
|---|---|---|---|
| Default candidate | [Open replay](run-2026-12-29T13-16-25-365Z-HsBueX/proof/replay.html) · [Match + orders](run-2026-12-29T13-16-25-365Z-HsBueX/proof/match.json) | 161 → 56 → 40 m | No |
| Explicit executable | [Open replay](run-2026-12-29T13-07-48-665Z-UqYzK8/proof/replay.html) · [Match + orders](run-2026-12-29T13-07-48-665Z-UqYzK8/proof/match.json) | 161 → 134 → 40 m | Yes |

[Run instructions and manual controls](../../Tests/Insurrection/README.md) · [Viewer preview](run-2026-12-29T13-07-48-665Z-UqYzK8/proof/inspector.png) · [Earlier Stage-J findings](report.md)

## Gameplay evidence

- **Seats and targeting.** Gale P2, Rook P3, Vale P4 and Pip P5 joined in that order. IDs came from the admitted peers and on-screen placards, not fixed rows or default names. Officer Rook [cannot steer](run-2026-12-29T13-16-25-365Z-HsBueX/proof/01-crew-Rook.png). A [wrong-deck F](run-2026-12-29T13-16-25-365Z-HsBueX/proof/02-hatch-Rook.png) produces no strike. Rook and Vale mutiny; Pip cuts Vale below, Gale returns fire on Rook above, then Rook hits Gale eight times, 240 → 0 HP. [Crossfire](run-2026-12-29T13-16-25-365Z-HsBueX/proof/04-return-fire-Gale.png) · [Promotion](run-2026-12-29T13-16-25-365Z-HsBueX/proof/05-takeover-Rook.png).
- **Authority.** [Medbay](run-2026-12-29T13-16-25-365Z-HsBueX/proof/05-medbay-Gale.png) suppresses J and Space. Gale returns as a 120 HP deckhand, denied both [1](run-2026-12-29T13-16-25-365Z-HsBueX/proof/06-recovered-Gale.png) and [Enter](run-2026-12-29T13-16-25-365Z-HsBueX/proof/06-refused-Gale.png). The server records the rejected course with unchanged navigation. [Rook’s Enter](run-2026-12-29T13-16-25-365Z-HsBueX/proof/07-underway-Rook.png) engages the pilot and moves all four; it stops at 40 m.
- **Defence.** Vale raises the flag alone, climbs and [wounds Rook](run-2026-12-29T13-16-25-365Z-HsBueX/proof/08-wounded-Rook.png) from 166 to 134 HP. Below, [Vale selects Gale at 4.0 m instead of Pip at 2.4 m](run-2026-12-29T13-16-25-365Z-HsBueX/proof/08-intercept-Vale.png). Only Gale takes that shot. Gale, Pip and Gale strike back with cutlasses (117 → 74 → 31 → 0 HP). [Vale falls](run-2026-12-29T13-16-25-365Z-HsBueX/proof/10-suppressed-Vale.png), then [returns as officer](run-2026-12-29T13-16-25-365Z-HsBueX/proof/11-watch-Vale.png), still denied the helm. Rook remains captain.

## Camera finding · reproduced twice, not established as a regression

**Keelwing’s aft roof hides the targeted captain from the on-foot attacker.** At 1366 × 850, Lean graphics, leave Gale at the helm. As Rook, raise mutiny in **J**, press **3** and remain at the top-deck hatch. Click Gale’s hostile row at 10.0 m. Press **F**, then close **J** on both clients. Rook sees Gale’s gold placard and brackets over a blank roof, with no visible captain model. The shot still reduces Gale from 240 to 208 HP. Gale's reverse camera shows both characters. Closing the panel does not resolve the obstruction.

- Default: [Rook](run-2026-12-29T13-16-25-365Z-HsBueX/proof/04-sight-Rook.png) / [Gale](run-2026-12-29T13-16-25-365Z-HsBueX/proof/04-sight-Gale.png). Independent: [Rook](run-2026-12-29T13-07-48-665Z-UqYzK8/proof/04-sight-Rook.png) / [Gale](run-2026-12-29T13-07-48-665Z-UqYzK8/proof/04-sight-Gale.png). [Vale targeting the replacement captain](run-2026-12-29T13-07-48-665Z-UqYzK8/proof/08-wounded-Vale.png).
- **Already known:** fire from below, quickly climb and fire again. The [old hatch warning can overlap the successful hit](run-2026-12-29T13-07-48-665Z-UqYzK8/proof/04-return-fire-Rook.png). This was timing-dependent, unlike the roof. Stage-J’s misleading medbay controls and Enter advice did not recur. The defenders deliberately walked apart, so this is not a claim that overlapping spawns were fixed.

## Separate release compatibility check

The same runner and all 28 checks also passed against the fresh local **Stage-R** using `--release 'D:/space pirates/Evidence/Builds/Stage-R'` (different rules DLL and Flight assets). [Replay](run-2026-12-29T13-24-20-930Z-tayXsh/proof/replay.html) · [Match](run-2026-12-29T13-24-20-930Z-tayXsh/proof/match.json). The course ran 161 → 125 → 40 m. The roof still occluded the captain in [Rook's view](run-2026-12-29T13-24-20-930Z-tayXsh/proof/04-sight-Rook.png), but [Gale's view](run-2026-12-29T13-24-20-930Z-tayXsh/proof/04-sight-Gale.png) showed both players. This run is not counted in the Stage-Q totals.

## Scope and audit

`node Playtest/qa/insurrection.mjs` uses the release EXE on 127.0.0.1:39519 and a local-only test host on :39520 with the same unmodified release DLL. The retail Host button binds all interfaces and was not used. Four real guest sessions drove the visible controls, including the ship’s captain. No test orders or damage were injected. Both runs passed the offline audit, all 28 checks and offline Chrome replay checks. All four left via the menu, zero connections remained, no saves or browser errors were recorded, and both ports were released. Earlier rehearsal diagnostics and the Stage-J report have been retained; neither is counted as a Stage-Q pass.
