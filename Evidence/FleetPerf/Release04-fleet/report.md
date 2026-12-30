# FleetPerf · Release04-fleet

**REGRESSION ALERT**

Flight Test, Chromium 159.0.8154.113 · ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11) · 2026-12-29T15:12:34.021Z

Input: `Evidence\Release04\Fleet` · stage assets: `Evidence\Builds\Stage-Release04B\Flight` · detail check: lod.

Flight JS SHA-256: `d2b37391365861d1eb29adcbac218bf46634f969f07a1352dda6064157b8c6ae`  
Offline .NET packet tape SHA-256: `d8f8d90cd0036c1ecdcd31a99eafd1a52a52c86fda577541b8215ddffd971912`

Single page, 1280×720 CSS px, DPR 1. 12 undocked crews × 12 berths, four designs. 2 windows × 120 measured draws per case; 40 warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.

## Frame pacing and work

All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.

| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.json) | 240 | 120.01 | 8.33 | 8.30 | 8.40 | 8.50 | 8.60 | 0 / 0 / 0 | 2.70 | 4.95 (30) | 403 | 808648 | 30–52 |
| [Lean-range](Lean-range.json) | 240 | 120.02 | 8.33 | 8.30 | 8.50 | 8.50 | 8.50 | 0 / 0 / 0 | 2.40 | 2.72 (30) | 324 | 763294 | 27–43 |
| [High-packed](High-packed.json) | 240 | 120.01 | 8.33 | 8.30 | 8.40 | 8.50 | 8.50 | 0 / 0 / 0 | 6.30 | 7.92 (30) | 871 | 1869592 | 30–52 |
| [High-range](High-range.json) | 240 | 120.01 | 8.33 | 8.30 | 8.50 | 8.50 | 8.50 | 0 / 0 / 0 | 5.30 | 6.33 (30) | 791 | 1791308 | 27–43 |

## Field proof and retained memory

PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.

| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.png) | 1280×720 | Off | 12 / 12 | 4 / 8 | 3 / 8 | 13.27 | 124.22 | 309 / 51 / 38 |
| [Lean-range](Lean-range.png) | 1280×720 | Off | 8 / 8 | 4 / 4 | 3 / 4 | 12.94 | 124.20 | 300 / 51 / 38 |
| [High-packed](High-packed.png) | 1280×720 | 1536×1536 | 12 / 12 | 4 / 8 | 3 / 8 | 15.27 | 124.51 | 351 / 59 / 58 |
| [High-range](High-range.png) | 1280×720 | 1536×1536 | 10 / 10 | 4 / 6 | 3 / 6 | 14.91 | 124.49 | 346 / 59 / 58 |

## Loss, relaunch and teardown

Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.

| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|
| Lean | 1 | 12 | 12 | 13.00 → 11.46 | 124.72 → 122.36 | 283 / 49 / 37 |
| Lean | 2 | 12 | 12 | 13.04 → 11.53 | 124.72 → 122.36 | 283 / 49 / 37 |
| Lean | 3 | 12 | 12 | 13.17 → 11.66 | 124.72 → 122.36 | 283 / 49 / 37 |
| Lean | 4 | 12 | 12 | 13.19 → 11.68 | 124.72 → 122.36 | 283 / 49 / 37 |
| Lean | 5 | 12 | 12 | 13.24 → 11.69 | 124.72 → 122.36 | 283 / 49 / 37 |
| High | 1 | 12 | 12 | 14.58 → 12.42 | 125.00 → 122.36 | 284 / 56 / 57 |
| High | 2 | 12 | 12 | 14.58 → 12.43 | 125.00 → 122.36 | 284 / 56 / 57 |
| High | 3 | 12 | 12 | 14.63 → 12.48 | 125.00 → 122.36 | 284 / 56 / 57 |
| High | 4 | 12 | 12 | 14.59 → 12.44 | 125.00 → 122.36 | 284 / 56 / 57 |
| High | 5 | 12 | 12 | 14.60 → 12.44 | 125.00 → 122.36 | 284 / 56 / 57 |

## Before / after

Reference: `Evidence\FleetPerf\Release04-full`. Signed change = candidate minus reference. Positive work/time/memory deltas cost more. 

| Case | Metric | Before | After | Change | % |
|---|---|---:|---:|---:|---:|
| Lean-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-packed | p95 | 8.50 | 8.40 | -0.10 | -1.18 |
| Lean-packed | p99 | 8.50 | 8.50 | 0.00 | 0.00 |
| Lean-packed | frameMean | 8.33 | 8.33 | +0.00 | +0.01 |
| Lean-packed | submitP95 | 2.80 | 2.70 | -0.10 | -3.57 |
| Lean-packed | gpuP95 | 5.14 | 4.95 | -0.19 | -3.63 |
| Lean-packed | calls | 673.00 | 403.00 | -270.00 | -40.12 |
| Lean-packed | triangles | 1967010.00 | 808648.00 | -1158362.00 | -58.89 |
| Lean-packed | heapMiB | 13.12 | 13.27 | +0.15 | +1.12 |
| Lean-packed | backingMiB | 122.00 | 124.22 | +2.22 | +1.82 |
| Lean-packed | geometries | 264.00 | 309.00 | +45.00 | +17.05 |
| Lean-packed | textures | 38.00 | 51.00 | +13.00 | +34.21 |
| Lean-packed | programs | 38.00 | 38.00 | 0.00 | 0.00 |
| Lean-range | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-range | p95 | 8.50 | 8.50 | 0.00 | 0.00 |
| Lean-range | p99 | 8.50 | 8.50 | 0.00 | 0.00 |
| Lean-range | frameMean | 8.33 | 8.33 | -0.00 | -0.01 |
| Lean-range | submitP95 | 2.40 | 2.40 | -0.00 | -0.00 |
| Lean-range | gpuP95 | 2.50 | 2.72 | +0.22 | +8.89 |
| Lean-range | calls | 459.00 | 324.00 | -135.00 | -29.41 |
| Lean-range | triangles | 1342438.00 | 763294.00 | -579144.00 | -43.14 |
| Lean-range | heapMiB | 12.64 | 12.94 | +0.30 | +2.34 |
| Lean-range | backingMiB | 121.98 | 124.20 | +2.22 | +1.82 |
| Lean-range | geometries | 255.00 | 300.00 | +45.00 | +17.65 |
| Lean-range | textures | 38.00 | 51.00 | +13.00 | +34.21 |
| Lean-range | programs | 38.00 | 38.00 | 0.00 | 0.00 |
| Lean-teardown | heapMiB | 11.26 | 11.69 | +0.44 | +3.87 |
| Lean-teardown | backingMiB | 120.14 | 122.36 | +2.22 | +1.85 |
| Lean-teardown | geometries | 218.00 | 283.00 | +65.00 | +29.82 |
| Lean-teardown | textures | 36.00 | 49.00 | +13.00 | +36.11 |
| Lean-teardown | programs | 37.00 | 37.00 | 0.00 | 0.00 |
| Lean-teardown | liveHeapMiB | 13.06 | 13.24 | +0.18 | +1.35 |
| Lean-teardown | liveBackingMiB | 122.49 | 124.72 | +2.22 | +1.81 |
| Lean-teardown | replaceP95 | 4.60 | 6.60 | +2.00 | +43.48 |
| High-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-packed | p95 | 8.40 | 8.40 | 0.00 | 0.00 |
| High-packed | p99 | 8.50 | 8.50 | 0.00 | 0.00 |
| High-packed | frameMean | 8.33 | 8.33 | -0.00 | -0.01 |
| High-packed | submitP95 | 4.00 | 6.30 | +2.30 | +57.50 |
| High-packed | gpuP95 | 5.20 | 7.92 | +2.72 | +52.35 |
| High-packed | calls | 1371.00 | 871.00 | -500.00 | -36.47 |
| High-packed | triangles | 4186228.00 | 1869592.00 | -2316636.00 | -55.34 |
| High-packed | heapMiB | 15.42 | 15.27 | -0.15 | -0.97 |
| High-packed | backingMiB | 122.28 | 124.51 | +2.22 | +1.82 |
| High-packed | geometries | 286.00 | 351.00 | +65.00 | +22.73 |
| High-packed | textures | 46.00 | 59.00 | +13.00 | +28.26 |
| High-packed | programs | 58.00 | 58.00 | 0.00 | 0.00 |
| High-range | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-range | p95 | 8.50 | 8.50 | 0.00 | 0.00 |
| High-range | p99 | 8.50 | 8.50 | 0.00 | 0.00 |
| High-range | frameMean | 8.33 | 8.33 | +0.00 | +0.00 |
| High-range | submitP95 | 3.70 | 5.30 | +1.60 | +43.24 |
| High-range | gpuP95 | 6.13 | 6.33 | +0.20 | +3.21 |
| High-range | calls | 1163.00 | 791.00 | -372.00 | -31.99 |
| High-range | triangles | 3482920.00 | 1791308.00 | -1691612.00 | -48.57 |
| High-range | heapMiB | 14.92 | 14.91 | -0.01 | -0.08 |
| High-range | backingMiB | 122.26 | 124.49 | +2.22 | +1.82 |
| High-range | geometries | 281.00 | 346.00 | +65.00 | +23.13 |
| High-range | textures | 46.00 | 59.00 | +13.00 | +28.26 |
| High-range | programs | 58.00 | 58.00 | 0.00 | 0.00 |
| High-teardown | heapMiB | 11.95 | 12.44 | +0.49 | +4.14 |
| High-teardown | backingMiB | 120.14 | 122.36 | +2.22 | +1.85 |
| High-teardown | geometries | 219.00 | 284.00 | +65.00 | +29.68 |
| High-teardown | textures | 43.00 | 56.00 | +13.00 | +30.23 |
| High-teardown | programs | 57.00 | 57.00 | 0.00 | 0.00 |
| High-teardown | liveHeapMiB | 14.80 | 14.60 | -0.20 | -1.35 |
| High-teardown | liveBackingMiB | 122.78 | 125.00 | +2.22 | +1.81 |
| High-teardown | replaceP95 | 4.00 | 6.30 | +2.30 | +57.50 |

## Alerts

- Lean-packed.geometries: 264.00 -> 309.00
- Lean-packed.textures: 38.00 -> 51.00
- Lean-range.geometries: 255.00 -> 300.00
- Lean-range.textures: 38.00 -> 51.00
- Lean-teardown.geometries: 218.00 -> 283.00
- Lean-teardown.textures: 36.00 -> 49.00
- High-packed.submitP95: 4.00 -> 6.30
- High-packed.gpuP95: 5.20 -> 7.92
- High-packed.geometries: 286.00 -> 351.00
- High-packed.textures: 46.00 -> 59.00
- High-range.submitP95: 3.70 -> 5.30
- High-range.geometries: 281.00 -> 346.00
- High-range.textures: 46.00 -> 59.00
- High-teardown.geometries: 219.00 -> 284.00
- High-teardown.textures: 43.00 -> 56.00

See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.
