# 113 · Cold launch Cancel → immediate retry duplicates the world

**Reproduced on Stage-Q and release source.** This is separate from leaving a prepared voyage. On a cold tab hold only the first `hull/cabin.json` response, launch 05, Cancel while loading, launch 02 immediately, dock and open Trade. Deliver the held response. Exit, launch 05 and exit again. Control: deliver the response and let preparation finish *before* retrying.

| Both targets | Control | Immediate retry |
|---|---:|---:|
| Yard loads / completion order | 1 / 1,2,3 | 2 / 2,1,3 |
| Replacement render packet after the held load | present | cleared while game active |
| Scene roots after 02 / after 05 | 17 / 17 | 44 / 44 |
| Original market after second exit | hidden | attached with `visible=true` |

`Playtest/src/flight.js:131–132` (`q113-witness`) reuses one Ocean; its `run` guard is **after** `prepare`. Both calls pass `Playtest/src/stage.js:51–53` before `ready`. The stale call adds another system and market (54–68), then clears the current packet via `reset()` (77, 88). Only 02 and the later 05 emit starts. Share one in-flight preparation per Ocean, clear the promise on success or rejection, and retain the launch guard. Another guard *after* the await cannot prevent the mutation.

Repro from the project root: `node Tests/Reembark/run.mjs NEW_LABEL 1 source --fx --cold --from=q113-witness` (for Stage-Q, use `stage-q --fx --cold`; unique labels). [Stage-Q](q113-coldQ/result.json) · [release source](q113-witnessCold/result.json) → `cold.{control,immediate}`; compare `before`, `settled`, `menu.world.sceneChildren`, `nextMenu.world.sceneChildren` and `final`. Both raw runs fail the scene-count assertion as intended.

**Test-only fix, not applied:** append `--candidate` with a fresh label. The [three-line diff](../../Tests/Reembark/single-preparation.diff) on the same archived source and tape [passed](q113-witnessFix/result.json): one request and load, 17 roots after both exits, packet intact and no visible orphan. Concurrent first-asset failures shared one rejection and a later attempt retried. Compare 05 [before](q113-witnessCold/retry-05.png) / [after](q113-witnessFix/retry-05.png). No production edits.
