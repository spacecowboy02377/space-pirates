# FleetPerf · Release04-B

**REGRESSION ALERT**

Flight Test, Chromium 159.0.8154.113 · ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11) · 2026-12-29T15:03:36.785Z

Input: `Evidence\Builds\Stage-Release04B\Flight` · stage assets: `Evidence\Builds\Stage-Release04B\Flight` · detail check: lod.

Flight JS SHA-256: `89fb2768ffe4514a4b2ce13cf5aca7aa572be3fb6298fdad3fa7d9a62763ecd8`  
Offline .NET packet tape SHA-256: `97f59fac64f1d2a500cc4c14b1ca61ead2455c725b71dbfb1644e624818e3fcd`

Single page, 1280×720 CSS px, DPR 1. 12 undocked crews × 12 berths, four designs. 2 windows × 120 measured draws per case; 40 warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.

## Frame pacing and work

All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.

| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.json) | 240 | 120.00 | 8.33 | 8.30 | 8.50 | 8.50 | 8.60 | 0 / 0 / 0 | 2.70 | 4.64 (30) | 403 | 809524 | 35–53 |
| [Lean-range](Lean-range.json) | 240 | 120.01 | 8.33 | 8.30 | 8.40 | 8.50 | 8.50 | 0 / 0 / 0 | 2.80 | 5.12 (30) | 324 | 764462 | 29–45 |
| [High-packed](High-packed.json) | 240 | 120.01 | 8.33 | 8.30 | 8.40 | 8.50 | 8.50 | 0 / 0 / 0 | 3.40 | 4.13 (30) | 871 | 1870258 | 35–53 |
| [High-range](High-range.json) | 240 | 120.01 | 8.33 | 8.30 | 8.50 | 8.50 | 8.50 | 0 / 0 / 0 | 3.10 | 4.25 (30) | 791 | 1791460 | 29–45 |

## Field proof and retained memory

PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.

| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.png) | 1280×720 | Off | 12 / 12 | 4 / 8 | 3 / 8 | 13.62 | 123.88 | 309 / 51 / 38 |
| [Lean-range](Lean-range.png) | 1280×720 | Off | 8 / 8 | 4 / 4 | 3 / 4 | 13.29 | 123.86 | 300 / 51 / 38 |
| [High-packed](High-packed.png) | 1280×720 | 1536×1536 | 12 / 12 | 4 / 8 | 3 / 8 | 15.62 | 124.16 | 351 / 59 / 58 |
| [High-range](High-range.png) | 1280×720 | 1536×1536 | 10 / 10 | 4 / 6 | 3 / 6 | 15.25 | 124.14 | 346 / 59 / 58 |

## Loss, relaunch and teardown

Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.

| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|
| Lean | 1 | 12 | 12 | 13.35 → 11.81 | 124.37 → 122.02 | 283 / 49 / 37 |
| Lean | 2 | 12 | 12 | 13.38 → 11.88 | 124.37 → 122.02 | 283 / 49 / 37 |
| Lean | 3 | 12 | 12 | 13.51 → 12.01 | 124.37 → 122.02 | 283 / 49 / 37 |
| Lean | 4 | 12 | 12 | 13.52 → 12.02 | 124.37 → 122.02 | 283 / 49 / 37 |
| Lean | 5 | 12 | 12 | 13.57 → 12.04 | 124.37 → 122.02 | 283 / 49 / 37 |
| High | 1 | 12 | 12 | 14.92 → 12.76 | 124.66 → 122.02 | 284 / 56 / 57 |
| High | 2 | 12 | 12 | 14.92 → 12.77 | 124.66 → 122.02 | 284 / 56 / 57 |
| High | 3 | 12 | 12 | 14.97 → 12.82 | 124.66 → 122.02 | 284 / 56 / 57 |
| High | 4 | 12 | 12 | 14.93 → 12.78 | 124.66 → 122.02 | 284 / 56 / 57 |
| High | 5 | 12 | 12 | 14.93 → 12.78 | 124.66 → 122.02 | 284 / 56 / 57 |

## Before / after

Reference: `Evidence\FleetPerf\I-match-detail`. Signed change = candidate minus reference. Positive work/time/memory deltas cost more. 

| Case | Metric | Before | After | Change | % |
|---|---|---:|---:|---:|---:|
| Lean-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-packed | p95 | 8.50 | 8.50 | 0.00 | 0.00 |
| Lean-packed | p99 | 8.70 | 8.50 | -0.20 | -2.30 |
| Lean-packed | frameMean | 8.72 | 8.33 | -0.38 | -4.39 |
| Lean-packed | submitP95 | 4.40 | 2.70 | -1.70 | -38.64 |
| Lean-packed | gpuP95 | 4.62 | 4.64 | +0.03 | +0.62 |
| Lean-packed | calls | 673.00 | 403.00 | -270.00 | -40.12 |
| Lean-packed | triangles | 1967648.00 | 809524.00 | -1158124.00 | -58.86 |
| Lean-packed | heapMiB | 12.84 | 13.62 | +0.77 | +6.02 |
| Lean-packed | backingMiB | 121.22 | 123.88 | +2.67 | +2.20 |
| Lean-packed | geometries | 264.00 | 309.00 | +45.00 | +17.05 |
| Lean-packed | textures | 47.00 | 51.00 | +4.00 | +8.51 |
| Lean-packed | programs | 38.00 | 38.00 | 0.00 | 0.00 |
| Lean-range | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-range | p95 | 8.50 | 8.40 | -0.10 | -1.18 |
| Lean-range | p99 | 8.60 | 8.50 | -0.10 | -1.16 |
| Lean-range | frameMean | 8.33 | 8.33 | -0.00 | -0.01 |
| Lean-range | submitP95 | 4.10 | 2.80 | -1.30 | -31.71 |
| Lean-range | gpuP95 | 4.56 | 5.12 | +0.56 | +12.17 |
| Lean-range | calls | 459.00 | 324.00 | -135.00 | -29.41 |
| Lean-range | triangles | 1343724.00 | 764462.00 | -579262.00 | -43.11 |
| Lean-range | heapMiB | 12.31 | 13.29 | +0.98 | +7.92 |
| Lean-range | backingMiB | 121.19 | 123.86 | +2.67 | +2.20 |
| Lean-range | geometries | 255.00 | 300.00 | +45.00 | +17.65 |
| Lean-range | textures | 47.00 | 51.00 | +4.00 | +8.51 |
| Lean-range | programs | 38.00 | 38.00 | 0.00 | 0.00 |
| Lean-teardown | heapMiB | 11.98 | 12.04 | +0.05 | +0.43 |
| Lean-teardown | backingMiB | 121.37 | 122.02 | +0.65 | +0.53 |
| Lean-teardown | geometries | 218.00 | 283.00 | +65.00 | +29.82 |
| Lean-teardown | textures | 45.00 | 49.00 | +4.00 | +8.89 |
| Lean-teardown | programs | 37.00 | 37.00 | 0.00 | 0.00 |
| Lean-teardown | liveHeapMiB | 12.77 | 13.57 | +0.81 | +6.33 |
| Lean-teardown | liveBackingMiB | 121.71 | 124.37 | +2.67 | +2.19 |
| Lean-teardown | replaceP95 | 9.40 | 4.30 | -5.10 | -54.26 |
| High-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-packed | p95 | 10.40 | 8.40 | -2.00 | -19.23 |
| High-packed | p99 | 11.80 | 8.50 | -3.30 | -27.97 |
| High-packed | frameMean | 8.45 | 8.33 | -0.12 | -1.42 |
| High-packed | submitP95 | 9.30 | 3.40 | -5.90 | -63.44 |
| High-packed | gpuP95 | 8.43 | 4.13 | -4.30 | -51.03 |
| High-packed | calls | 1371.00 | 871.00 | -500.00 | -36.47 |
| High-packed | triangles | 4188516.00 | 1870258.00 | -2318258.00 | -55.35 |
| High-packed | heapMiB | 15.15 | 15.62 | +0.47 | +3.07 |
| High-packed | backingMiB | 121.50 | 124.16 | +2.67 | +2.19 |
| High-packed | geometries | 286.00 | 351.00 | +65.00 | +22.73 |
| High-packed | textures | 55.00 | 59.00 | +4.00 | +7.27 |
| High-packed | programs | 58.00 | 58.00 | 0.00 | 0.00 |
| High-range | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-range | p95 | 8.80 | 8.50 | -0.30 | -3.41 |
| High-range | p99 | 10.20 | 8.50 | -1.70 | -16.67 |
| High-range | frameMean | 8.33 | 8.33 | +0.00 | +0.01 |
| High-range | submitP95 | 7.90 | 3.10 | -4.80 | -60.76 |
| High-range | gpuP95 | 7.12 | 4.25 | -2.87 | -40.31 |
| High-range | calls | 1163.00 | 791.00 | -372.00 | -31.99 |
| High-range | triangles | 3483914.00 | 1791460.00 | -1692454.00 | -48.58 |
| High-range | heapMiB | 14.66 | 15.25 | +0.59 | +4.02 |
| High-range | backingMiB | 121.48 | 124.14 | +2.67 | +2.19 |
| High-range | geometries | 281.00 | 346.00 | +65.00 | +23.13 |
| High-range | textures | 55.00 | 59.00 | +4.00 | +7.27 |
| High-range | programs | 58.00 | 58.00 | 0.00 | 0.00 |
| High-teardown | heapMiB | 13.62 | 12.78 | -0.83 | -6.10 |
| High-teardown | backingMiB | 121.37 | 122.02 | +0.65 | +0.53 |
| High-teardown | geometries | 219.00 | 284.00 | +65.00 | +29.68 |
| High-teardown | textures | 52.00 | 56.00 | +4.00 | +7.69 |
| High-teardown | programs | 57.00 | 57.00 | 0.00 | 0.00 |
| High-teardown | liveHeapMiB | 14.55 | 14.93 | +0.39 | +2.65 |
| High-teardown | liveBackingMiB | 121.99 | 124.66 | +2.67 | +2.18 |
| High-teardown | replaceP95 | 7.20 | 3.80 | -3.40 | -47.22 |

## Alerts

- Lean-packed.geometries: 264.00 -> 309.00
- Lean-range.geometries: 255.00 -> 300.00
- Lean-teardown.geometries: 218.00 -> 283.00
- High-packed.geometries: 286.00 -> 351.00
- High-range.geometries: 281.00 -> 346.00
- High-teardown.geometries: 219.00 -> 284.00

See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.
