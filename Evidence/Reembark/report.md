# 52 · Flight whole-world teardown and re-entry — Stage-L

**No cumulative visual-effect leak was observed. The menu did retain the last match.** In the longest uninterrupted test, one tab entered Flight 120 times across 100 new worlds. None of the previous match’s watched objects survived the next entry. But stock Flight kept the just-departed world in memory at every exit, including after all real 18-second launch deadlines had expired. The effects contributed to that retained world; they did not create a growing chain of older ones.

**Proposed only:** [release-on-leave.diff](../../Tests/Reembark/release-on-leave.diff). It released the last world and pending launch timeouts on **102/102 exits** across two matched replays. No game source, installed client, shared stage, save or Unity project was changed. [Automated verification](verification.json) · [Reproduction](../../Tests/Reembark/README.md)

## What ran

One headless Chrome 159.0.8154.113 window, one offline context, one 800 × 450 tab per run, Lean, muted, hardware WebGL2 (ANGLE/D3D11, RTX 3080). Runs were serial. No private network listener or real microphone. Each run kept the same document, renderer and game transport through the whole measurement. A same-tab page reload and further launch, cancel and timeout checks ran **after** the trend, not between matches.

The Stage-L DLL created fresh `GameSession` worlds, ran orders, and serialized `Instruments` and world views. Private host/peer sessions passed game messages directly in memory. Flight received these views over an in-page stand-in for its WebSocket after the harness checked the matching UI command. Every launch sent a start; every exit sent one stop. The simulated pilot walked, changed rooms, visited Trade, and left from both market and cabin; the host lost and restored a peer; an officer disconnected and resumed the same reserved slot in a later frame, then returned automatically when the host ended. Solo progress went through an in-memory ledger. Mining, live fire, shield, damage, hull split, rescue and a new ship ID were also exercised. The extra FX run seeded a disabled target 46 m away for an officer boarding order. Damage used the game’s `Hit` method. No mock render counts or hand-built world JSON.

| Data | New worlds | Entries | Entries after warmup | Packets | Menu held world | Peak queued launch timers |
|---|---:|---:|---:|---:|---:|---:|
| [Stock, long](sustained/result.json) | 100 | 120 | 108 | 1,160 | 120 | 30 |
| [Stock, paired](stock/result.json) | 50 | 60 | 48 | 580 | 60 | 28 |
| [Final, paired](proposal/result.json) | 50 | 60 | 48 | 580 | 0 | 1 |
| [Stock + boarding](fx-stock/result.json) | 36 | 42 | 28 | 366 | 42 | 30 |
| [Final + boarding](fx-proposal/result.json) | 36 | 42 | 28 | 366 | 0 | 1 |

The paired tapes were byte-identical between variants. The count difference between entries and new worlds is intentional: each round resumes one officer in an existing world. Excluded from the above table: two intermediate runs isolating render bindings, all post-reload controls, and a browser-only control. Across all three stock runs, **222/222 menus** retained their current generation; **0** prior generations remained at re-entry. These are separate runs, not one 222-entry tab.

## Warmed counts

First two complete rounds excluded. Each listed value repeated for that route. Stock pre-exit counts and stock menu counts were identical. Final-patch pre-exit counts matched stock. GL textures include Three's four WebGLState placeholder textures; the program count agrees between `renderer.info.programs` and active GL handles. A reference is the sum of program `usedTimes`, not an additional program.

| Exit route | Programs | Textures Three / GL | Geometries | Program refs | GL buffers / VAOs | DOM elements / CDP nodes | Match witnesses still live |
|---|---:|---:|---:|---:|---:|---:|---:|
| Solo market | 43 | 56 / 60 | 273 | 328 | 1,136 / 315 | 243 / 1,022 | 48 |
| Private host cabin | 43 | 56 / 60 | 268 | 325 | 1,114 / 308 | 247 / 1,030 | 55 |
| Officer market | 42 | 56 / 60 | 262 | 323 | 1,086 / 304 | 241 / 1,018 | 30 |
| Resumed officer cabin, host ends | 42 | 56 / 60 | 262 | 323 | 1,086 / 302 | 239 / 1,017 | 38 |
| Solo mining | 42 | 55 / 59 | 269 | 329 | 1,116 / 307 | 237 / 1,014 | 42 |
| Private grapnels (extra FX run) | 42 | 55 / 59 | 270 | 330 | 1,122 / 308 | 237 / 1,013 | 64 |
| Raid, split and rescue | 43 | 59 / 63 | 280 | 337 | 1,157 / 323 | 237 / 1,013 | 67 |
| **Final patch, any menu** | **41** | **53 / 57** | **258** | **321** | **1,070 / 296** | unchanged by route | **0** |

- **Listeners and callbacks:** 23 persistent event registrations (11 window, 1 document, 9 sky, 1 form, 1 join field), all 23 at every menu. Raw CDP counts 23–25 during play matched those 23 plus live `AudioBufferSourceNode.onended` callbacks. Two documents in the counter were one HTML and one XML document, not extra tabs. One pending game rAF, no draws on menu, one movement renewal only while W was held, no residual interval. No extra audio buses or one-shots on menu. Stock timers accumulated temporarily under rapid cycling, then all fired harmlessly; they were not permanent, and were not the cause of world retention.
- **Real submissions:** 17 tagged groups in the FX run, including curtains, wake, livery, pose rigs, cabin, market seals, cutter, dust, grapnels, sparks, interception, pressure, salvos and wreckage. Across both stock/final pairs, all **930 rendered views** matched on Three counts; all **204 entry/pre-exit checkpoints** matched on active GL counts and every launch on the set of submitted groups. No unexpected page/console errors, GL errors, context loss or microphone requests. These are lifecycle checks, not pixel identity or an FPS benchmark.
- Captures: [host cabin](proposal/host-cabin.png), [officer market](proposal/join-market.png), [resumed player](proposal/resume-launch.png), [cutting](proposal/mine-cutting.png), [grapnels](fx-proposal/board-grapnels.png), [split](proposal/raid-split.png), [rescue](proposal/raid-relaunch.png).

## What actually stayed alive

1. **The last world.** Stock `flight.js` cleared UI-level state on `leave()`, but `scene.reset()` ran on the next successful entry. Menu rendering stopped, so `Ocean` still owned its packet, ship and hand, the fleet and effect roots. At stock raid idle 67 weak witnesses remained, including two vessels, ten lode roots, jet geometries and materials, cloth, damage clones, a badge map, a scar, pressure and interception meshes. The scene still had 148 opaque and 7 transparent render items. After the patch the render lists were empty and none of the 4,864 tracked match witnesses across the two patched runs survived exit. Witness counts are probes, not an exhaustive count of every JavaScript allocation.
2. **Effect attributes.** The FX probe measured 635,904 bytes of field attributes, 105,984 of breach attributes and 49,152 of grapnel attributes. The [intermediate variant](fx-lists-only/result.json) cleared world and draw lists but still retained three breach buffers on all six raid exits. Three r174 caches current binding attributes separately from its render lists. A single idle `resetState()` removed those three weak references and lowered backing storage by exactly 105,984 bytes. Doing that alone on stock left all 11 watched raid objects/buffers in place. The final patch clears both paths. No previous generation’s buffers survived re-entry even on stock.
3. **Reusable assets.** Same renderer-lifetime root IDs across first and last inspections for cabin, market, deck, berth, cutter, sparks, salvos, wreckage and slipstream. The yard held 9 models, 4 LOD entries and 19 materials; Foley held 20 buffers. Salvo, wreckage and slipstream attribute stores were 618,240, 104,880 and 5,472 bytes. The warmed cutter pool stayed at one in these scenarios. We did not dispose shared assets or the renderer. Scene traversal counts can overlap shared storage; they are not a VRAM estimate.
4. **Heap and native wrappers.** In the 120-entry stock run, post-GC JS heap rose by 777,720–893,712 bytes from round 3 to 20 depending on route; backing storage drift was only 1–47 bytes. [Heap census](sustained/heap.json) shows the biggest shallow increases from round 2 to idle were V8 instruction streams (+553,280 bytes) and trusted byte arrays (+187,688), plus engine metadata and timing entries. They are different measurements, not a complete reconciliation. In the 60-entry pair the final post-GC raid idle was 824,320 JS bytes and 3,454,614 backing bytes below stock. All patched menus after warmup had 115,291,807 backing bytes. JS usage still moved; this is not a claim of zero total heap growth.

### Why the growing `WebGLProgram` heap count was not a growing live-program count

The long run created 225 programs and explicitly deleted 182; **43 remained active** at the raid menu. The native heap had 63, 117, 133, 150, 165, 169, 169, 169 program objects at rounds 2, 8, 10, 12, 14, 16, 18, 20. At every sample, native count equalled the union of active Three program IDs and the latest 128 allocations (or all if fewer). A Blink vector and hash table each held at most 128 program references. Uniform locations stayed at 908, shaders 86, textures 63, buffers 1,157. [Browser-only control](driver/result.json): link, unbind and delete 512 trivial programs per arm with no game or Three. Every `isProgram` was false after deletion. Without `KHR_parallel_shader_compile` there were zero native program objects after GC; enabling it alone reproduced 16, 64, 128, 128, 128, 128 native objects after 16, 64, 128, 192, 320, 512 deletions. That cap is an observation of this Chrome build, not a cross-browser guarantee.

## Recommendation and limits

Use the [two-file proposal](../../Tests/Reembark/release-on-leave.diff) if returning memory at menu matters. Cancel the launch timer on first valid state or leave, keep its generation guard, reset a populated scene on exit, clear direct player references and room visibility, discard the last render lists and release the last binding. The real unanswered-join deadline still triggered exactly once at about 18 seconds; cancellation left zero pending callbacks. Rebuilding the frozen pristine sources gave the exact staged Flight bundle hash; applying the diff to those temporary copies produced the tested candidate. The working source changed around the launch error handler during this test. [Working-tree context refresh](working-context.diff) contains the identical 11 added and 4 removed lines, with different surrounding context; it passed `git apply --check` against the working tree. These are alternatives, not two patches to stack. **Only the Stage-L reconstruction was runtime-tested.**

This isolates client-side teardown and visual retention under Lean on one driver. It does not measure native host process lifetime, TCP behavior, live voice, disk saves, Unity, other quality levels, exact GPU memory or an older pre-FX build. It establishes behavior with the current FX exercised, not a historical regression date.
