# 126 · Sail pivots, current Flight source

**Integrated** only the two `Damage` hunks from [pivots.patch](../../../Tests/LeanScene/pivots.patch) into [ships.js](../../../Playtest/src/ships.js). The previous Stage-L module was not substituted. A rig owns its two pivot references. Refresh them **and their ancestors before** the unchanged-hole-ID return, so interpolation, split offset, first draw after a swap, and held-packet repairs see the current pose. No changes to projection, shaders, wind, wake, LOD policy, gameplay or the renderer's normal traversal.

## CPU results

[Before edit: private candidate](preflight.json) · [Working tree: paired run](live.json) · [Controls](controls.json) · [Integrated regression log](live-regressions.json)

| Workload | Object3D compositions including Three scene walk | Reduction | Extra mesh compositions before that walk |
|---|---:|---:|---:|
| Range, 8 hulls, 160 draws | 171,010 → 100,600 | 41.17% | 65,330 → 0 |
| Packed, 12 hulls, 160 draws | 236,794 → 141,224 | 40.36% | 88,070 → 0 |

Each combat trace uses the same recorded 80 packets plus one held draw per packet. At held tick 77 the absolute reductions are 476 and 697. These are **operation counts for the tested CPU subset**, not frame-time percentages. They include Ocean snapshot-driven hull state, pose, repairs, crew, camera, sparks, wreckage and the Three scene walk, not the sky, HUD, independent combat systems, GL, textures or decoding. Snapshot execution itself is outside the count. The renderer-side walk still made exactly 193,500 compositions across the two workloads. No current GPU, FPS, pixel, Unity or full-frame result is claimed. The [original Stage-L images](../report.md) remain historical evidence only.

- Seven paired replays: exact pre-render matrix/anchor/uniform and post-traversal scene/geometry digests over 1,035 draws. Unmodified packet serialization checked every step. Four moving designs plus the torn Ghost casualty: 682 split draws, 4,774 section pivot and mesh vertex checks, 406 tier changes across the casualty runs, 58/58 torn split draws retained the witnessed cut. Worst position error below 1e−9 m. All 282 combat tool observations aligned before the scene walk. The preflight and direct production runs matched, including source dependencies, counts and geometry digests.
- [Mesh checks](live-geometry.json) matched [stock](before-geometry.json) and [private trial](preflight-geometry.json). The active projection and actual eight hull GLBs reproduced the archived 57 shots / 114 paired-skin placements across 20 curtains and all 2,978 archived impacts through 290 → 291 → 226 → 225 m and repair. All eight FarTears web mesh/cut files and the handoff receipt matched byte-for-byte. Simulation inputs were replayed, not regenerated.
- 16/16 current pivot and Aftermath tests passed. SceneShift passed 232 poses, 80 swaps, 1,368 attachment checks; CanvasWind passed all 20 curtains. The separate moving-parent stress case exposed a stale inverse on stock; the candidate passed 144 raw pivot checks and 30 held tool alignments across 56 swaps. The stock traversal control made 1,578 unnecessary mesh updates versus zero now.
- **Pre-existing test issue:** `Tests/Wakes/flight.mjs:26–30` selects all new visible meshes by name, so it counts the Ghost's `Heraldry` on `Stern` as a third drive. The same assertion failed before and after. The untouched test was not used to approve this change. The new jet-identity test checks the six actual attachments per rig, signed and mixed trim, drive power states and post-walk matrices across 192 observations and 28 swaps.
- Full cull is distinct from a tier swap. The tested `stage.js` snapshot did not pass `wreckage.witness(a)` when recreating a vessel. The Aftermath full-cull checks supply that shared witness directly; this change does not integrate the separate [stage handoff](../../Aftermath/stage-handoff.diff).

## Rerun from the project root (Node, no browser)

```sh
node --no-warnings --test Tests/LeanScene/current.test.mjs Tests/Aftermath/flight.mjs
node --no-warnings Tests/SceneShift/flight.mjs
node --no-warnings Tests/CanvasWind/flight.mjs
node Tests/LeanScene/compare-current.mjs
node Tests/LeanScene/mesh-current.mjs
```

The paired comparison pins the pre-edit `before.js` and the exact integrated source (LF-normalized SHA-256), selecting the former in an isolated Node process and importing the latter directly. Reruns do not replace evidence; `--record=<new-label>` writes exclusively. `--trial` was used only before applying the change. The older `check-proposal.mjs` expects a not-yet-applied checkout; use `git apply --reverse --check Tests/LeanScene/pivots.patch` for the landed version.
