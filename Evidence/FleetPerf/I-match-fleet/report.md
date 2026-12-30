# FleetPerf · I-match-fleet

**REGRESSION ALERT**

Flight Test, Chromium 159.0.8154.113 · ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11) · 2026-12-29T09:45:29.873Z

Input: `Playtest\QA-LOD-Fleet` · stage assets: `Evidence\Builds\Stage-I\Flight` · detail check: lod.

Flight JS SHA-256: `57a90d9249c08ee2424f8602156c772497fe445eab5531b48a929c6c55455a6e`  
Offline .NET packet tape SHA-256: `97f59fac64f1d2a500cc4c14b1ca61ead2455c725b71dbfb1644e624818e3fcd`

Single page, 1280×720 CSS px, DPR 1. 12 undocked crews × 12 berths, four designs. 2 windows × 120 measured draws per case; 40 warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.

## Frame pacing and work

All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.

| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.json) | 240 | 114.27 | 8.75 | 8.30 | 8.50 | 8.60 | 113.70 | 1 / 1 / 1 | 5.70 | 4.67 (30) | 403 | 809574 | 35–53 |
| [Lean-range](Lean-range.json) | 240 | 119.55 | 8.36 | 8.30 | 8.50 | 10.60 | 15.30 | 0 / 0 / 0 | 5.30 | 7.97 (30) | 324 | 764578 | 29–45 |
| [High-packed](High-packed.json) | 240 | 117.23 | 8.53 | 8.30 | 10.20 | 14.30 | 34.30 | 1 / 0 / 0 | 9.40 | 7.73 (30) | 871 | 1871956 | 35–53 |
| [High-range](High-range.json) | 240 | 120.00 | 8.33 | 8.30 | 8.60 | 12.10 | 13.60 | 0 / 0 / 0 | 7.80 | 6.90 (30) | 791 | 1792426 | 29–45 |

## Field proof and retained memory

PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.

| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.png) | 1280×720 | Off | 12 / 12 | 4 / 8 | 3 / 8 | 12.96 | 123.44 | 309 / 60 / 38 |
| [Lean-range](Lean-range.png) | 1280×720 | Off | 8 / 8 | 4 / 4 | 3 / 4 | 12.59 | 123.42 | 300 / 60 / 38 |
| [High-packed](High-packed.png) | 1280×720 | 1536×1536 | 12 / 12 | 4 / 8 | 3 / 8 | 14.96 | 123.72 | 351 / 68 / 58 |
| [High-range](High-range.png) | 1280×720 | 1536×1536 | 10 / 10 | 4 / 6 | 3 / 6 | 14.60 | 123.70 | 346 / 68 / 58 |

## Loss, relaunch and teardown

Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.

| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|
| Lean | 1 | 12 | 12 | 12.67 → 11.86 | 123.93 → 123.60 | 283 / 58 / 37 |
| Lean | 2 | 12 | 12 | 12.71 → 11.93 | 123.93 → 123.60 | 283 / 58 / 37 |
| Lean | 3 | 12 | 12 | 12.84 → 12.05 | 123.93 → 123.60 | 283 / 58 / 37 |
| Lean | 4 | 12 | 12 | 12.86 → 12.08 | 123.93 → 123.60 | 283 / 58 / 37 |
| Lean | 5 | 12 | 12 | 12.91 → 12.08 | 123.93 → 123.60 | 283 / 58 / 37 |
| High | 1 | 12 | 12 | 14.30 → 13.41 | 124.21 → 123.60 | 284 / 65 / 57 |
| High | 2 | 12 | 12 | 14.30 → 13.42 | 124.21 → 123.60 | 284 / 65 / 57 |
| High | 3 | 12 | 12 | 14.35 → 13.47 | 124.21 → 123.60 | 284 / 65 / 57 |
| High | 4 | 12 | 12 | 14.31 → 13.43 | 124.21 → 123.60 | 284 / 65 / 57 |
| High | 5 | 12 | 12 | 14.31 → 13.43 | 124.21 → 123.60 | 284 / 65 / 57 |

## Before / after

Reference: `Evidence\FleetPerf\I-match-detail`. Signed change = candidate minus reference. Positive work/time/memory deltas cost more. 

| Case | Metric | Before | After | Change | % |
|---|---|---:|---:|---:|---:|
| Lean-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-packed | p95 | 8.50 | 8.50 | 0.00 | 0.00 |
| Lean-packed | p99 | 8.70 | 8.60 | -0.10 | -1.15 |
| Lean-packed | frameMean | 8.72 | 8.75 | +0.04 | +0.40 |
| Lean-packed | submitP95 | 4.40 | 5.70 | +1.30 | +29.55 |
| Lean-packed | gpuP95 | 4.62 | 4.67 | +0.05 | +1.13 |
| Lean-packed | calls | 673.00 | 403.00 | -270.00 | -40.12 |
| Lean-packed | triangles | 1967648.00 | 809574.00 | -1158074.00 | -58.86 |
| Lean-packed | heapMiB | 12.84 | 12.96 | +0.11 | +0.87 |
| Lean-packed | backingMiB | 121.22 | 123.44 | +2.22 | +1.83 |
| Lean-packed | geometries | 264.00 | 309.00 | +45.00 | +17.05 |
| Lean-packed | textures | 47.00 | 60.00 | +13.00 | +27.66 |
| Lean-packed | programs | 38.00 | 38.00 | 0.00 | 0.00 |
| Lean-range | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-range | p95 | 8.50 | 8.50 | 0.00 | 0.00 |
| Lean-range | p99 | 8.60 | 10.60 | +2.00 | +23.26 |
| Lean-range | frameMean | 8.33 | 8.36 | +0.03 | +0.39 |
| Lean-range | submitP95 | 4.10 | 5.30 | +1.20 | +29.27 |
| Lean-range | gpuP95 | 4.56 | 7.97 | +3.40 | +74.61 |
| Lean-range | calls | 459.00 | 324.00 | -135.00 | -29.41 |
| Lean-range | triangles | 1343724.00 | 764578.00 | -579146.00 | -43.10 |
| Lean-range | heapMiB | 12.31 | 12.59 | +0.28 | +2.27 |
| Lean-range | backingMiB | 121.19 | 123.42 | +2.22 | +1.83 |
| Lean-range | geometries | 255.00 | 300.00 | +45.00 | +17.65 |
| Lean-range | textures | 47.00 | 60.00 | +13.00 | +27.66 |
| Lean-range | programs | 38.00 | 38.00 | 0.00 | 0.00 |
| Lean-teardown | heapMiB | 11.98 | 12.08 | +0.10 | +0.83 |
| Lean-teardown | backingMiB | 121.37 | 123.60 | +2.22 | +1.83 |
| Lean-teardown | geometries | 218.00 | 283.00 | +65.00 | +29.82 |
| Lean-teardown | textures | 45.00 | 58.00 | +13.00 | +28.89 |
| Lean-teardown | programs | 37.00 | 37.00 | 0.00 | 0.00 |
| Lean-teardown | liveHeapMiB | 12.77 | 12.91 | +0.14 | +1.11 |
| Lean-teardown | liveBackingMiB | 121.71 | 123.93 | +2.22 | +1.83 |
| Lean-teardown | replaceP95 | 9.40 | 7.70 | -1.70 | -18.09 |
| High-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-packed | p95 | 10.40 | 10.20 | -0.20 | -1.92 |
| High-packed | p99 | 11.80 | 14.30 | +2.50 | +21.19 |
| High-packed | frameMean | 8.45 | 8.53 | +0.08 | +0.91 |
| High-packed | submitP95 | 9.30 | 9.40 | +0.10 | +1.08 |
| High-packed | gpuP95 | 8.43 | 7.73 | -0.69 | -8.24 |
| High-packed | calls | 1371.00 | 871.00 | -500.00 | -36.47 |
| High-packed | triangles | 4188516.00 | 1871956.00 | -2316560.00 | -55.31 |
| High-packed | heapMiB | 15.15 | 14.96 | -0.20 | -1.30 |
| High-packed | backingMiB | 121.50 | 123.72 | +2.22 | +1.83 |
| High-packed | geometries | 286.00 | 351.00 | +65.00 | +22.73 |
| High-packed | textures | 55.00 | 68.00 | +13.00 | +23.64 |
| High-packed | programs | 58.00 | 58.00 | 0.00 | 0.00 |
| High-range | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-range | p95 | 8.80 | 8.60 | -0.20 | -2.27 |
| High-range | p99 | 10.20 | 12.10 | +1.90 | +18.63 |
| High-range | frameMean | 8.33 | 8.33 | +0.00 | +0.01 |
| High-range | submitP95 | 7.90 | 7.80 | -0.10 | -1.27 |
| High-range | gpuP95 | 7.12 | 6.90 | -0.22 | -3.03 |
| High-range | calls | 1163.00 | 791.00 | -372.00 | -31.99 |
| High-range | triangles | 3483914.00 | 1792426.00 | -1691488.00 | -48.55 |
| High-range | heapMiB | 14.66 | 14.60 | -0.06 | -0.41 |
| High-range | backingMiB | 121.48 | 123.70 | +2.22 | +1.83 |
| High-range | geometries | 281.00 | 346.00 | +65.00 | +23.13 |
| High-range | textures | 55.00 | 68.00 | +13.00 | +23.64 |
| High-range | programs | 58.00 | 58.00 | 0.00 | 0.00 |
| High-teardown | heapMiB | 13.62 | 13.43 | -0.18 | -1.35 |
| High-teardown | backingMiB | 121.37 | 123.60 | +2.22 | +1.83 |
| High-teardown | geometries | 219.00 | 284.00 | +65.00 | +29.68 |
| High-teardown | textures | 52.00 | 65.00 | +13.00 | +25.00 |
| High-teardown | programs | 57.00 | 57.00 | 0.00 | 0.00 |
| High-teardown | liveHeapMiB | 14.55 | 14.31 | -0.24 | -1.62 |
| High-teardown | liveBackingMiB | 121.99 | 124.21 | +2.22 | +1.82 |
| High-teardown | replaceP95 | 7.20 | 6.90 | -0.30 | -4.17 |

## Alerts

- Lean-packed.submitP95: 4.40 -> 5.70
- Lean-packed.geometries: 264.00 -> 309.00
- Lean-packed.textures: 47.00 -> 60.00
- Lean-range.submitP95: 4.10 -> 5.30
- Lean-range.gpuP95: 4.56 -> 7.97
- Lean-range.geometries: 255.00 -> 300.00
- Lean-range.textures: 47.00 -> 60.00
- Lean-teardown.geometries: 218.00 -> 283.00
- Lean-teardown.textures: 45.00 -> 58.00
- High-packed.geometries: 286.00 -> 351.00
- High-packed.textures: 55.00 -> 68.00
- High-range.geometries: 281.00 -> 346.00
- High-range.textures: 55.00 -> 68.00
- High-teardown.geometries: 219.00 -> 284.00
- High-teardown.textures: 52.00 -> 65.00

See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.
