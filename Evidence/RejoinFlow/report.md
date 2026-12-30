# Stage-J · real Flight restart

**PASS twice, 29 December 2026.** Chrome 159.0.8154.113, 1366 × 768, Lean, sound off. Solo only. Both attempts used a new browser, one tab, a new empty save directory and two successive instances of the frozen player at `http://127.0.0.1:39456/`. Each player printed its own bind banner. No release assets or runtime files changed.

| Evidence | Player PIDs | Restart ready → Reload click | New socket → Set sail click | Neutral simulation ticks before key-up |
| --- | --- | ---: | ---: | ---: |
| [Pass 1](run-2026-12-29T10-29-46-248Z-nAy7Zr/proof/report.json) | 51524 → 51304 | 1500 ms | 1380 ms | 43 |
| [Pass 2](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/report.json) | 41248 → 53088 | 1509 ms | 1410 ms | 59 |

## Observed recovery

- [Banked at Anchorage](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/03-banked.png): hull 24, one pressure suit, 165 cr, Iron run signed. [At loss](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/04-underway.png): 84 in the hold, contract progress 1, **D + E + W + Right Arrow** still down. The live player was terminated without sending stop or releasing the keys.
- [One recovery action](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/05-lost.png), focus on the status, Tab reaches **Reload flight deck**. Exact message: “Local flight deck disconnected.” “Choose hull 24 after reloading. The last successful port save, if any, keeps credits, equipment and any accepted contract, not cargo, contract progress or position.” The tip reads “If Flight has closed, run PLAY.cmd again.”
- No socket reopened on restart alone. The explicit click reloaded the same URL in the same tab; the history contained one Flight entry before and after. A new idle socket did not issue a command until the separate **Set sail** action. One solo start per socket, no private join or duplicate start.
- [Restored helm](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/08-restored.png): first movement `(0,0,0)`, no aim offset, 0% sail, 0.0 m/s, original spawn and facing, no pilot or stale event history. [Trade](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/09-trade.png) showed 165 cr, a 35 s tank and Iron run pending. Unbanked cargo and progress reset. The ship spawned **undocked**, within docking range. [One redock](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/11-log.png) produced one service, zero deliveries, contracts completed or pay. The [actual ledger](run-2026-12-29T10-30-48-798Z-Ch5aTX/Captain-24.json) matched the pre-crash bank.

## Remaining user-facing issues

| Severity | Reproduction and observed result | Practical consequence |
| --- | --- | --- |
| Medium · recovery | After stopping the replacement player, click Reload while it is still down. [Chrome replaces the card](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/early.png) with “This site can’t be reached” / `ERR_CONNECTION_REFUSED`. The [card looks unchanged even once the server is ready](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/06-waiting.png). | There is no readiness indicator. Restart **first**; use the newly printed URL if the port differs. The old tab retries its old address. |
| Medium · menu | After successful reload, [hull 02 / Raid / four hands](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/07-menu.png) replace [24 / Free sail / five hands](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/01-initial.png). Harrier, Lean and Sound off survived. | Re-select the saved hull and voyage options before Set sail. The new menu does not flag the saved hull; choosing the default accesses a different ledger. |
| Low · selection | While disconnected, click [05 Silk Knife](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/13-selection.png). The portrait and highlight change while the card still says “Choose hull 24 after reloading.” | The selection looks actionable even though it cannot launch the voyage. The card correctly refers to the original save. |
| Low · conflicting prompts | [Redock immediately](run-2026-12-29T10-30-48-798Z-Ch5aTX/proof/10-redock.png). The temporary startup hint still says “O dock” alongside “O to cast off” and “Anchorage • serviced”. | Follow the current Trade action, not the lingering startup hint. |

**Boundary:** Same-port recovery was tested, not normal launcher behavior. `Playtest/Host/Program.cs` defaults `--port` to `0` when omitted; a plain `PLAY.cmd` restart need not reuse the previous browser origin. Do not infer that an old tab or origin-scoped preferences follow a port change. The private TCP field is unrelated. No private host, remote connection, Unity Editor or real audio was exercised.

[Rerun and offline verification](../../Tests/RejoinFlow/README.md). The earlier development trace ending `6RyIza` is not counted: its initial verifier incorrectly rejected idle heartbeats during renderer preparation. Final runs passed online and offline. Each retained 14 screenshots, no browser exceptions or console errors, and only the intentional failed navigation at teardown. Both child processes and the browser closed on each run.
