# Insurrection | Stage-J | 29 December 2026

**PASS twice.** Four muted Lean Chromium contexts, one Keelwing, ordinary Crew menus and keys. Both the takeover and suppression completed without a functional blocker. All clients agreed on the four ranks and HP at the recorded checkpoints. No browser errors or game saves. The host closed after each run.

[Latest match + inputs](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/match.json) · [Independent match](run-2026-12-29T10-23-11-316Z-wVPCmj/proof/match.json) · [Controls and reproduction](../../Tests/Insurrection/README.md)

| What the players saw | Proof frames |
|---|---|
| Rook was an officer who could not steer. A shot from below could not reach Captain Gale. | [Before](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/01-crew-Rook.png) · [Declaration](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/02-declared-Gale.png) · [Hatch](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/02-hatch-Rook.png) |
| Vale joined Rook. Pip defended below with a cutlass. Gale fired back at Rook. Eight successful sidearm shots from Rook took Gale from 240 to 0 HP. | [Crossfire](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/04-return-fire-Gale.png) · [Rook seized the helm](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/05-takeover-Rook.png) |
| Gale recovered at 120 HP as deckhand. Both **1** and **Enter** failed. Rook’s **Enter** took the ship from 137 m to 40 m off Iron · 2. | [Gale refused](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/06-recovered-Gale.png) · [Course refused](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/06-refused-Gale.png) · [Rook underway](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/07-underway-Rook.png) |
| Vale then mutinied alone. Gale no longer had a sidearm. Gale and Pip put Vale in medbay with three cutlass blows. Vale recovered at 160 HP as officer, still unable to take Rook’s helm. | [Gale defends](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/09-defence-Gale.png) · [Vale down](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/10-suppressed-Rook.png) · [Recovered officer](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/11-watch-Vale.png) |

## UX issues, not authority failures

- **Medium:** [Medbay](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/05-medbay-Gale.png) still offers mutiny and shows throttle, lance and volley at 0 HP. The attempted command returns “Recovering in the medbay.” After recovery, pressing Enter tells the demoted player to take a helm they cannot use.
- **Medium:** Lower-deck players overlap at the grating. [Pip's nameplate obscures Vale](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/09-defence-Gale.png) at 0.0 m. Selecting the named Crew row still works.
- **Low:** The [wrong-deck warning](run-2026-12-29T10-28-15-366Z-Kkf6U1/proof/04-return-fire-Rook.png) briefly remains after a successful top-deck hit, despite the 10 m range and Gale’s drop to 208 HP.

Live: `node Playtest/qa/insurrection.mjs` · Offline: `node Tests/Insurrection/verify.mjs run-2026-12-29T10-28-15-366Z-Kkf6U1`.
