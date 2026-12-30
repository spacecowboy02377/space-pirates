# FleetPerf · Release04-repeat

**REGRESSION ALERT**

Flight Test, Chromium 159.0.8154.113 · ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11) · 2026-12-29T15:08:46.915Z

Input: `Evidence\Builds\Stage-Release04B\Flight` · stage assets: `Evidence\Builds\Stage-Release04B\Flight` · detail check: lod.

Flight JS SHA-256: `89fb2768ffe4514a4b2ce13cf5aca7aa572be3fb6298fdad3fa7d9a62763ecd8`  
Offline .NET packet tape SHA-256: `97f59fac64f1d2a500cc4c14b1ca61ead2455c725b71dbfb1644e624818e3fcd`

Single page, 1280×720 CSS px, DPR 1. 12 undocked crews × 12 berths, four designs. 2 windows × 120 measured draws per case; 40 warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.

## Frame pacing and work

All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.

| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.json) | 240 | 120.00 | 8.33 | 8.30 | 8.50 | 8.60 | 11.70 | 0 / 0 / 0 | 3.70 | 4.47 (30) | 403 | 809368 | 35–53 |
| [Lean-range](Lean-range.json) | 240 | 120.01 | 8.33 | 8.30 | 8.50 | 8.60 | 8.70 | 0 / 0 / 0 | 2.80 | 4.53 (30) | 324 | 764426 | 29–45 |
| [High-packed](High-packed.json) | 240 | 120.00 | 8.33 | 8.30 | 8.50 | 8.50 | 8.70 | 0 / 0 / 0 | 4.40 | 6.14 (30) | 871 | 1870402 | 35–53 |
| [High-range](High-range.json) | 240 | 120.02 | 8.33 | 8.30 | 8.50 | 8.70 | 11.10 | 0 / 0 / 0 | 4.00 | 5.84 (30) | 791 | 1791448 | 29–45 |

## Field proof and retained memory

PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.

| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.png) | 1280×720 | Off | 12 / 12 | 4 / 8 | 3 / 8 | 13.58 | 123.88 | 309 / 51 / 38 |
| [Lean-range](Lean-range.png) | 1280×720 | Off | 8 / 8 | 4 / 4 | 3 / 4 | 13.25 | 123.86 | 300 / 51 / 38 |
| [High-packed](High-packed.png) | 1280×720 | 1536×1536 | 12 / 12 | 4 / 8 | 3 / 8 | 15.59 | 124.16 | 351 / 59 / 58 |
| [High-range](High-range.png) | 1280×720 | 1536×1536 | 10 / 10 | 4 / 6 | 3 / 6 | 15.22 | 124.14 | 346 / 59 / 58 |

## Loss, relaunch and teardown

Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.

| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|
| Lean | 1 | 12 | 12 | 13.31 → 11.77 | 124.37 → 122.02 | 283 / 49 / 37 |
| Lean | 2 | 12 | 12 | 13.35 → 11.84 | 124.37 → 122.02 | 283 / 49 / 37 |
| Lean | 3 | 12 | 12 | 13.48 → 11.97 | 124.37 → 122.02 | 283 / 49 / 37 |
| Lean | 4 | 12 | 12 | 13.48 → 11.98 | 124.37 → 122.02 | 283 / 49 / 37 |
| Lean | 5 | 12 | 12 | 13.53 → 12.00 | 124.37 → 122.02 | 283 / 49 / 37 |
| High | 1 | 12 | 12 | 14.89 → 12.73 | 124.66 → 122.02 | 284 / 56 / 57 |
| High | 2 | 12 | 12 | 14.88 → 12.74 | 124.66 → 122.02 | 284 / 56 / 57 |
| High | 3 | 12 | 12 | 14.93 → 12.78 | 124.66 → 122.02 | 284 / 56 / 57 |
| High | 4 | 12 | 12 | 14.89 → 12.75 | 124.66 → 122.02 | 284 / 56 / 57 |
| High | 5 | 12 | 12 | 14.90 → 12.75 | 124.66 → 122.02 | 284 / 56 / 57 |

## Before / after

Reference: `Evidence\FleetPerf\Release04-B`. Signed change = candidate minus reference. Positive work/time/memory deltas cost more. 

| Case | Metric | Before | After | Change | % |
|---|---|---:|---:|---:|---:|
| Lean-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-packed | p95 | 8.50 | 8.50 | 0.00 | 0.00 |
| Lean-packed | p99 | 8.50 | 8.60 | +0.10 | +1.18 |
| Lean-packed | frameMean | 8.33 | 8.33 | 0.00 | 0.00 |
| Lean-packed | submitP95 | 2.70 | 3.70 | +1.00 | +37.04 |
| Lean-packed | gpuP95 | 4.64 | 4.47 | -0.18 | -3.84 |
| Lean-packed | calls | 403.00 | 403.00 | 0.00 | 0.00 |
| Lean-packed | triangles | 809524.00 | 809368.00 | -156.00 | -0.02 |
| Lean-packed | heapMiB | 13.62 | 13.58 | -0.03 | -0.24 |
| Lean-packed | backingMiB | 123.88 | 123.88 | 0.00 | 0.00 |
| Lean-packed | geometries | 309.00 | 309.00 | 0.00 | 0.00 |
| Lean-packed | textures | 51.00 | 51.00 | 0.00 | 0.00 |
| Lean-packed | programs | 38.00 | 38.00 | 0.00 | 0.00 |
| Lean-range | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-range | p95 | 8.40 | 8.50 | +0.10 | +1.19 |
| Lean-range | p99 | 8.50 | 8.60 | +0.10 | +1.18 |
| Lean-range | frameMean | 8.33 | 8.33 | +0.00 | +0.01 |
| Lean-range | submitP95 | 2.80 | 2.80 | 0.00 | 0.00 |
| Lean-range | gpuP95 | 5.12 | 4.53 | -0.59 | -11.47 |
| Lean-range | calls | 324.00 | 324.00 | 0.00 | 0.00 |
| Lean-range | triangles | 764462.00 | 764426.00 | -36.00 | -0.00 |
| Lean-range | heapMiB | 13.29 | 13.25 | -0.03 | -0.24 |
| Lean-range | backingMiB | 123.86 | 123.86 | 0.00 | 0.00 |
| Lean-range | geometries | 300.00 | 300.00 | 0.00 | 0.00 |
| Lean-range | textures | 51.00 | 51.00 | 0.00 | 0.00 |
| Lean-range | programs | 38.00 | 38.00 | 0.00 | 0.00 |
| Lean-teardown | heapMiB | 12.04 | 12.00 | -0.04 | -0.31 |
| Lean-teardown | backingMiB | 122.02 | 122.02 | -0.00 | -0.00 |
| Lean-teardown | geometries | 283.00 | 283.00 | 0.00 | 0.00 |
| Lean-teardown | textures | 49.00 | 49.00 | 0.00 | 0.00 |
| Lean-teardown | programs | 37.00 | 37.00 | 0.00 | 0.00 |
| Lean-teardown | liveHeapMiB | 13.57 | 13.53 | -0.04 | -0.28 |
| Lean-teardown | liveBackingMiB | 124.37 | 124.37 | 0.00 | 0.00 |
| Lean-teardown | replaceP95 | 4.30 | 4.70 | +0.40 | +9.30 |
| High-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-packed | p95 | 8.40 | 8.50 | +0.10 | +1.19 |
| High-packed | p99 | 8.50 | 8.50 | 0.00 | 0.00 |
| High-packed | frameMean | 8.33 | 8.33 | +0.00 | +0.01 |
| High-packed | submitP95 | 3.40 | 4.40 | +1.00 | +29.41 |
| High-packed | gpuP95 | 4.13 | 6.14 | +2.01 | +48.73 |
| High-packed | calls | 871.00 | 871.00 | 0.00 | 0.00 |
| High-packed | triangles | 1870258.00 | 1870402.00 | +144.00 | +0.01 |
| High-packed | heapMiB | 15.62 | 15.59 | -0.03 | -0.21 |
| High-packed | backingMiB | 124.16 | 124.16 | 0.00 | 0.00 |
| High-packed | geometries | 351.00 | 351.00 | 0.00 | 0.00 |
| High-packed | textures | 59.00 | 59.00 | 0.00 | 0.00 |
| High-packed | programs | 58.00 | 58.00 | 0.00 | 0.00 |
| High-range | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-range | p95 | 8.50 | 8.50 | 0.00 | 0.00 |
| High-range | p99 | 8.50 | 8.70 | +0.20 | +2.35 |
| High-range | frameMean | 8.33 | 8.33 | -0.00 | -0.01 |
| High-range | submitP95 | 3.10 | 4.00 | +0.90 | +29.03 |
| High-range | gpuP95 | 4.25 | 5.84 | +1.59 | +37.48 |
| High-range | calls | 791.00 | 791.00 | 0.00 | 0.00 |
| High-range | triangles | 1791460.00 | 1791448.00 | -12.00 | -0.00 |
| High-range | heapMiB | 15.25 | 15.22 | -0.03 | -0.19 |
| High-range | backingMiB | 124.14 | 124.14 | 0.00 | 0.00 |
| High-range | geometries | 346.00 | 346.00 | 0.00 | 0.00 |
| High-range | textures | 59.00 | 59.00 | 0.00 | 0.00 |
| High-range | programs | 58.00 | 58.00 | 0.00 | 0.00 |
| High-teardown | heapMiB | 12.78 | 12.75 | -0.04 | -0.27 |
| High-teardown | backingMiB | 122.02 | 122.02 | +0.00 | +0.00 |
| High-teardown | geometries | 284.00 | 284.00 | 0.00 | 0.00 |
| High-teardown | textures | 56.00 | 56.00 | 0.00 | 0.00 |
| High-teardown | programs | 57.00 | 57.00 | 0.00 | 0.00 |
| High-teardown | liveHeapMiB | 14.93 | 14.90 | -0.03 | -0.23 |
| High-teardown | liveBackingMiB | 124.66 | 124.66 | 0.00 | 0.00 |
| High-teardown | replaceP95 | 3.80 | 6.40 | +2.60 | +68.42 |

## Alerts

- High-packed.submitP95: 3.40 -> 4.40
- High-packed.gpuP95: 4.13 -> 6.14
- High-range.gpuP95: 4.25 -> 5.84

See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.
