# 06 · Matched Flight LOD audit (CPU only)

**Recommendation:** keep the four far models. Trial `finish.patch` in the next isolated render test. It removes a separate shared first-repair allocation, not the 13 distinct far images. The main game and frozen cases are untouched. Results: `Evidence/LodBudget/summary.json`; private candidate: `Evidence/LodBudget/private/assets.js`.

## Attribution

| Stage-I hull GLBs | File bytes | Meshes | Vertex + index bytes | Embedded PNGs / bytes | Decoded RGBA8 base / with mips |
|---|---:|---:|---:|---:|---:|
| Four heroes | 31,386,840 | 175 | 27,378,960 | 9 / 3,821,471 | 34,775,040 / 46,366,432 |
| Four additional far | 2,836,008 | 65 | 2,331,072 | 13 / 433,163 | 3,671,040 / 4,894,588 |

- `Shipyard.load` retains both template sets. The far array bytes match the **entire** CDP backing-store delta at preparation and every battle checkpoint. Decoded image and mip bytes are separate payload calculations, **not** measured VRAM or extra CDP backing. All 22 embedded RGBA images differ. Only `10/Bow_blade` repeats a complete geometry (14,688 bytes); all repeated far attribute/index streams together total 46,464 bytes, including that blade. Do not replace distant paint or sails with hero resources.
- Lean uses 175 hero templates in Detail, versus 220 templates in Fleet: all 65 far, but the 20 near curtains use private moving geometry and no distant instance draws their hero rest buffers. On `cycle0` split, `CanvasWind.release()` restores those 20 in Fleet (220 → 240). Detail already saw them. That explains **+45 then +65** through High, with **+13 textures, +0 programs**. Empty counts are stable across all five cycles per level; High empty backing has an extra 9 bytes beyond the geometry delta.
- Main-pass hull calls fall 624 → 354 packed and 416 → 281 Lean range. Opaque material refreshes increase 95 → 107 and 85 → 97: four laminate, four ion, three flag and one blade add 53 texture slots. In each 120-frame CPU window: zero rig swaps or new hull geometries/materials, same 20 animated panels and 35,415,360 bytes of version-changed attributes (590,256 per fresh packet; zero on held frames). No extra flutter uploads are implied. Isolated Three material refresh takes **microseconds**, not the full millisecond gap.
- The stored Lean submit p95 rises 4.4 → 5.7 ms packed, 4.1 → 5.3 range. Draw p95 rises 4.0 → 5.3 and 3.8 → 5.0, even excluding frames with changed geometry/texture counts; no-packet draw p95 rises 3.3 → 4.4 and 2.8 → 4.6. Lean wall p95 remains 8.5 in both. Range Fleet submit p95 is 4.8 vs 7.1 in its two rounds with unchanged resources. The capture isolates this to the draw callback (includes HUD and driver waits), **not** snapshot decode or repeated LOD loads. It does not separate HUD, GL/driver and scheduling. No causal GPU attribution or p95 fix claimed.

## Verified change

At first packed repair (tick 30, hole 117) both original captures add 7 geometries and 9 textures; draw spikes to 97.1 / 112.6 ms. Real `Debris.sync` shows the first drone then, with seven merged meshes (76,720 bytes) and nine metal/gold/glass maps. `Shipyard.finish` cloned the same Sources with opposite `flipY`, which is part of Three r174's `WebGLTextures` key. The views are **not** nine duplicated CPU images, but require a second set of uploads. The private diff uses one upload orientation, preserving glTF mapping. Repeat-wrapped procedural boxes/pipes use −V and opposite normal Y to preserve the derivative bitangent. Static finish matrices are computed once.

- Additional drone texture keys **9 → 0**, avoiding 37,748,736 base bytes / 50,331,636 with mip levels. First repair still draws all seven meshes. This is common to both builds and does not explain steady-state p95.
- Actual `WebGLMaterials.refreshMaterialUniforms` texture matrix recomputations **391 → 70** packed, **341 → 50** Lean range. No change to geometry, UV/index bytes, embedded paint, hit/tear state, plume state or hull call counts. Check first repair and cabin/deck shading on a clean GPU before shipping; no new hardware timing or framebuffer verification here.

## Reproduce from the game root

```sh
node --no-warnings --test Tests/LodBudget/finish.test.mjs
node --no-warnings Tests/LodBudget/audit.mjs
git apply --check Tests/LodBudget/finish.patch
git apply --check --reverse -p3 --directory=Evidence/LodBudget/private Tests/LodBudget/finish.patch
```

The patch checks are dry runs. `inputs.mjs` checks bundle, tape and staged asset hashes, pins the archived crest data, substitutes local PNG/GLB loads for browser I/O and uses the installed Three cache key plus Source identity. The CPU replay uses the recorded packets at two deterministic callbacks per tick; snapshots, camera, vessel, damage and repair paths are from the frozen sources. Per-ship calls and triangles are checked against both archived audit windows. Only recorded Chromium runs supply frame times. `refreshCost` separately measures Node's material-only loop in interleaved batches, not shader, upload or frame time.
