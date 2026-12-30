# Solo launch review — offline Flight Test

**No unintended reset reproduced.** The previous failure was the test double rejecting the valid CSS selector `#hud > :not(#loss)` during Cancel. The replacement uses Chromium’s own selectors, form validation, focus, inert panels and button defaults. The game files and the [original evidence](../Results.md) were not edited for this review.

| Run from the game root | Exit | Result |
|---|---:|---|
| `python -B Tests/StartFresh/run.py` | 0 | Current behavior passed. Four distinct copy warnings. |
| `python -B Tests/StartFresh/run.py --strict-labels` | 1 | Same behavior. Missing copy only, detailed below. |
| `python -B Tests/StartFresh/run.py --proposal --strict-labels` | 0 | Same safety checks, no copy warnings. Temporary copies only. |
| `node --test Tests/StartFresh/labels.test.mjs` | 0 | Four label checks passed, including negative examples. |

[Comparison of rendered UI](Comparison.png) · [Commands, output and source fingerprints](Runs.md) · [Harness boundaries](../../../Tests/StartFresh/README.md) · [Exact wording experiment](../../../Tests/StartFresh/proposal.py)

## What the player sees

| Context | Current | Isolated wording trial — not applied |
|---|---|---|
| Solo, before launch | “Solo equipment saves at port. F1 opens the field guide.” Does not explain loading. | “Auto-loads this hull’s last port save, if any. F1: guide.” |
| Missing save | No first-frame acknowledgement in 8 launches. | “Hull 02 · No port save yet. Dock to save.” |
| Saved hull | Correct wallet, no load confirmation across 15 checks, including a saved default ledger. | “Hull 02 · Port save loaded.” |
| Explicit `fresh:true` over a bank | Docking advice, no replacement warning on any of the 4 hulls. **Protocol only.** | “Hull 02 · Fresh start. Docking replaces any port save.” |

The trial changes only the Solo hint and the success messages after `game.Begin`. It keeps **Set sail**, both encounter options and the original backup notice. Hull numbers come from the selected design; a 250-credit ledger saved at port is still a load. The change is not a second confirmation, a new UI path or a change to when saving occurs.

**Delivery matters.** The first HUD reset clears earlier messages. `game.Warn` with an incremented notice signal survived that reset. A separate negative control sent the same normal-load sentence via `Bridge.Note` only. `status` contained it but the painted toast was empty; strict mode correctly failed for that one category. A wallet, hidden status or unrelated dock hint is not a receipt.

**Lease feedback:** with a real `SoloSlot` holding 05, the ordinary request and explicit fresh request returned no world, no success notice and the correct red menu refusal. Another hull could launch immediately, and 05 loaded after release. In both variants the old 05 denial remained on screen after selecting 02, before the next launch. This is a separate, non-blocking stale-message issue, not a lock on 02. A future change could refresh the hint on changing away from the denied hull without clearing a disconnection error.

## Safety and stale expectations

- All four hulls launched in both Raid and Free sail, with empty and seeded storage. Empty undocked exits created no bank. Every normal load matched all ledger fields. Cancel during preparation sent only stop; cancellation after start ignored a late real world. Repeated submits, pause, leave, alternate docking and non-launch input preserved the bank.
- An explicit fresh run kept the old record through an undocked exit or a rejected dock. Only an accepted dock replaced that design’s primary (02: 8,302 → 250 cr via P then Space). All other primaries and the previous backup remained intact. The new value survived ordinary relaunch. A missing 10 primary was repaired from its real backup and showed the recovery notice instead of a generic success.
- The old warning demanding a Fresh button was backwards. There should be **no reset control**. Free sail means no raiders. The old controls-only toast is also historical: the current normal first-frame toast was empty. Enter on focused Resume legitimately resumes; the handler-only no-gameplay assertions still run separately.
- If normal `game.Warn` acknowledgements ship, review `Tests/BridgeFix/check.py:158,199,229`. Those three checks require an entirely empty `notice` on valid normal loads. Preserve their outfit, original-byte, status and recovery protections while distinguishing a normal receipt from a backup/error. This is a source-inspection compatibility note, not a live BridgeFix run.

Chromium 159.0.8154.113, Playwright Core 1.55.0, Node 20.11.0, Python 3.14.9, .NET SDK 10.0.404 targeting net8.0. Local HTML, CSS, fonts, Flight and HUD; audio, 3D, portraits and WebSocket transport substituted. Actual Bridge frames and private primary/backup files. The 1280×720 crops came from separate `--capture` passes during the review; final CLI comparisons used matching monitored inputs. No player saves, server, multiplayer, downloads, shared build, Unity run or commit.
