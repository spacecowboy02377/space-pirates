# 72 · Flight finish allocation

**Keep the 13 distant paint textures.** All 13 were used by draws with depth-passing samples in the 12-ship Lean replay. None is an interchangeable hero mip. The avoidable allocation was in `Shipyard.finish`: the glTF hulls and the procedural fittings shared decoded images but asked Three for opposite upload orientations. The [loader](../../Playtest/src/assets.js) now shares each upload, preserves separate UV transforms and corrects procedural normal handedness. No GLB, image, shader, quality setting or ship design was changed.

[Cabin, Chart, repair and deck](pair-39oQjT/fittings.png) · [Robot and cutout close-ups](pair-39oQjT/details.png) · [Fleet, tear and flare](pair-39oQjT/fleet.png) · [Four hull skins](pair-39oQjT/skins.png)

## Matched Flight render

| Checkpoint | Before | After | Mip-inclusive payload avoided |
|---|---:|---:|---:|
| First repair, tick 29 → 30, hole 117: new finish uploads | 9 | 0 | 50,331,636 B |
| First cabin after repair: further new finish uploads | 6 | 0 | 33,554,424 B |
| **Distinct finish WebGL textures after both** | **30** | **15** | **83,886,060 B (≈80 MiB)** |

This is one cumulative saving, not three. Both runs kept 30 Three texture views over 15 finish sources. The nine robot maps are metal, gold and glass; the other six are wood and cloth. GL storage, base uploads and mip generation were observed directly. Payload uses the actual 1,024² RGBA8/sRGB8-alpha8 formats and 11 levels, not measured driver VRAM or CPU image memory.

- The original renderer went **51 → 60 textures** at the first repair; the patched one stayed **51 → 51**. Both added seven geometries. The original camera hid the robot behind the hull. The opposite broadside on the same packet and the live cabin/deck repair all had seven depth-passing robot draws, 1,352 triangles.
- Static finish-only `updateMatrix` calls per rendered frame fell **403 → 0** at tick 30, **192 → 0** on cabin entry, **225 → 0** while repairing and **171 → 0** on deck. These are operation counts, not all UV work or milliseconds.
- Actual key orders included cabin, Tab open/close, H → R, deck, cabin, helm, lookout and flare. Repair 35 was working at tick 105 and sealed by 555; the exterior burn state remained. All matched draws, triangles, geometry/program counts, cameras, quality, shadows, plumes, damage and visibility checks passed.
- **24 matched frames plus 5 HUD pairs**, 960 × 540. **19 of 29** were pixel-identical, including the packed fleet, robot broadside, deck, all four hull skins, dark Shearwater, sail cutout and flare. Only cabin views differed: at most **15 of 518,400 pixels** per image, by **1/255** in RGB, with identical alpha. No console, page or GL errors.

## Cost of keeping distant paint

| Distant paint | Images | Mipped bytes | Why not substitute hero textures? |
|---|---:|---:|---|
| Hull trim | 4 | 4,194,288 | Atlases bake reduced-mesh details onto different UVs. |
| Flags | 3 | 44,964 | No corresponding hero mip has the same dimensions. |
| Canvas | 6 | 655,336 | Matching-size hero mip 3 differs on WebGL readback: mean absolute channel difference 3.16–6.92/255, peak 73/255. |

Together: **433,163 compressed PNG bytes**, **3,671,040 base RGBA8 bytes**, **4,894,588 bytes with mips (4.67 MiB)**. The separate 2,331,072-byte backing-store increase is geometry, not images. The [archived Stage-I audit](../LodBudget/summary.json) measured 95 → 107 opaque refreshes and 338 → 391 texture slots, against 624 → 354 main-camera hull calls and 1,967,648 → 809,574 median whole-frame triangles. Those are complete-tier comparisons, not a speedup attributed to paint. All 16 hull and 23 surface manifest entries agree between Stage I and M.

[Raw observations and hashes](pair-39oQjT/result.json) · [Frame and allocation comparison](pair-39oQjT/comparison.json) · [Full-size before](pair-39oQjT/before/) · [Full-size after](pair-39oQjT/after/) · [Method and reproduction](../../Tests/FinishFix/README.md)

Each A/B changed only the loader in otherwise identical source snapshots, using archived Stage-M resources and the hashed FleetPerf tape. The [first A/B](pair-39oQjT/first-result.json) and a repeat after the separate `stage.js` edit produced identical comparisons and identical hashes for all 58 captures across runs. Only one copy of each image is stored. `node Tests/FinishFix/verify.mjs pair-39oQjT` checks both sets of observations against those images. Seven CPU regression tests passed.

These were offline serial SwiftShader renders. They do **not** measure hardware timing, claim a steady-state p95 or FPS improvement, or exercise IBL context restoration.
