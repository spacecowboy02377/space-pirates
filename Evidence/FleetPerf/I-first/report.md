# FleetPerf · I-first

**REGRESSION ALERT**

Flight Test, Chromium 159.0.8154.113 · ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11) · 2026-12-29T09:34:36.819Z

Input: `Evidence\Builds\Stage-I\Flight` · stage assets: `Evidence\Builds\Stage-I\Flight` · detail check: lod.

Flight JS SHA-256: `69946bf1653e0385bb608199571f736769dceeaf18ccbae759509042107b389a`  
Offline .NET packet tape SHA-256: `1b157a0bd094794e8302f319c1778dfa2e98b49305aac0434469479525888897`

Single page, 1280×720 CSS px, DPR 1. 12 undocked crews × 12 berths, four designs. 2 windows × 120 measured draws per case; 40 warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.

## Frame pacing and work

All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.

| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.json) | 240 | 114.29 | 8.75 | 8.30 | 8.50 | 10.00 | 108.60 | 1 / 1 / 1 | 5.10 | 4.54 (30) | 403 | 809550 | 35–53 |
| [Lean-range](Lean-range.json) | 240 | 88.89 | 11.25 | 8.30 | 24.90 | 100.20 | 125.00 | 9 / 5 / 3 | 3.90 | 7.17 (30) | 324 | 764044 | 29–45 |
| [High-packed](High-packed.json) | 240 | 116.61 | 8.58 | 8.30 | 9.40 | 16.80 | 24.10 | 0 / 0 / 0 | 8.50 | 6.94 (30) | 871 | 1871920 | 35–53 |
| [High-range](High-range.json) | 240 | 119.50 | 8.37 | 8.30 | 8.60 | 9.80 | 14.60 | 0 / 0 / 0 | 7.50 | 6.98 (30) | 791 | 1792426 | 29–45 |

## Field proof and retained memory

PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.

| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.png) | 1280×720 | Off | 12 / 12 | 4 / 8 | 3 / 8 | 12.92 | 123.44 | 309 / 60 / 38 |
| [Lean-range](Lean-range.png) | 1280×720 | Off | 8 / 8 | 4 / 4 | 3 / 4 | 12.58 | 123.42 | 300 / 60 / 38 |
| [High-packed](High-packed.png) | 1280×720 | 1536×1536 | 12 / 12 | 4 / 8 | 3 / 8 | 14.91 | 123.72 | 351 / 68 / 58 |
| [High-range](High-range.png) | 1280×720 | 1536×1536 | 10 / 10 | 4 / 6 | 3 / 6 | 14.57 | 123.70 | 346 / 68 / 58 |

## Loss, relaunch and teardown

Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.

| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|
| Lean | 1 | 12 | 12 | 12.65 → 11.84 | 123.93 → 123.60 | 283 / 58 / 37 |
| Lean | 2 | 12 | 12 | 12.69 → 11.91 | 123.93 → 123.60 | 283 / 58 / 37 |
| Lean | 3 | 12 | 12 | 12.81 → 12.03 | 123.93 → 123.60 | 283 / 58 / 37 |
| Lean | 4 | 12 | 12 | 12.84 → 12.06 | 123.93 → 123.60 | 283 / 58 / 37 |
| Lean | 5 | 12 | 12 | 12.88 → 12.06 | 123.93 → 123.60 | 283 / 58 / 37 |
| High | 1 | 12 | 12 | 14.27 → 13.38 | 124.21 → 123.60 | 284 / 65 / 57 |
| High | 2 | 12 | 12 | 14.28 → 13.40 | 124.21 → 123.60 | 284 / 65 / 57 |
| High | 3 | 12 | 12 | 14.32 → 13.44 | 124.21 → 123.60 | 284 / 65 / 57 |
| High | 4 | 12 | 12 | 14.29 → 13.41 | 124.21 → 123.60 | 284 / 65 / 57 |
| High | 5 | 12 | 12 | 14.29 → 13.41 | 124.21 → 123.60 | 284 / 65 / 57 |

## Before / after

Reference: `Evidence\FleetPerf\reference`. Signed change = candidate minus reference. Positive work/time/memory deltas cost more. 

| Case | Metric | Before | After | Change | % |
|---|---|---:|---:|---:|---:|
| Lean-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-packed | p95 | 8.40 | 8.50 | +0.10 | +1.19 |
| Lean-packed | p99 | 8.50 | 10.00 | +1.50 | +17.65 |
| Lean-packed | frameMean | 8.51 | 8.75 | +0.24 | +2.85 |
| Lean-packed | submitP95 | 3.40 | 5.10 | +1.70 | +50.00 |
| Lean-packed | gpuP95 | 5.07 | 4.54 | -0.53 | -10.48 |
| Lean-packed | calls | 648.00 | 403.00 | -245.00 | -37.81 |
| Lean-packed | triangles | 1913260.00 | 809550.00 | -1103710.00 | -57.69 |
| Lean-packed | heapMiB | 11.16 | 12.92 | +1.76 | +15.77 |
| Lean-packed | backingMiB | 111.58 | 123.44 | +11.85 | +10.62 |
| Lean-packed | geometries | 236.00 | 309.00 | +73.00 | +30.93 |
| Lean-packed | textures | 43.00 | 60.00 | +17.00 | +39.53 |
| Lean-packed | programs | 28.00 | 38.00 | +10.00 | +35.71 |
| Lean-range | p50 | 8.30 | 8.30 | +0.00 | +0.00 |
| Lean-range | p95 | 8.50 | 24.90 | +16.40 | +192.94 |
| Lean-range | p99 | 8.50 | 100.20 | +91.70 | +1078.82 |
| Lean-range | frameMean | 8.33 | 11.25 | +2.92 | +35.01 |
| Lean-range | submitP95 | 2.40 | 3.90 | +1.50 | +62.50 |
| Lean-range | gpuP95 | 4.82 | 7.17 | +2.35 | +48.67 |
| Lean-range | calls | 458.00 | 324.00 | -134.00 | -29.26 |
| Lean-range | triangles | 1308688.00 | 764044.00 | -544644.00 | -41.62 |
| Lean-range | heapMiB | 10.55 | 12.58 | +2.03 | +19.27 |
| Lean-range | backingMiB | 111.57 | 123.42 | +11.84 | +10.61 |
| Lean-range | geometries | 228.00 | 300.00 | +72.00 | +31.58 |
| Lean-range | textures | 43.00 | 60.00 | +17.00 | +39.53 |
| Lean-range | programs | 28.00 | 38.00 | +10.00 | +35.71 |
| Lean-teardown | heapMiB | 10.15 | 12.06 | +1.91 | +18.86 |
| Lean-teardown | backingMiB | 111.57 | 123.60 | +12.03 | +10.78 |
| Lean-teardown | geometries | 212.00 | 283.00 | +71.00 | +33.49 |
| Lean-teardown | textures | 43.00 | 58.00 | +15.00 | +34.88 |
| Lean-teardown | programs | 26.00 | 37.00 | +11.00 | +42.31 |
| Lean-teardown | liveHeapMiB | 10.97 | 12.88 | +1.91 | +17.41 |
| Lean-teardown | liveBackingMiB | 111.58 | 123.93 | +12.35 | +11.07 |
| Lean-teardown | replaceP95 | 5.50 | 5.80 | +0.30 | +5.45 |
| High-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-packed | p95 | 8.40 | 9.40 | +1.00 | +11.90 |
| High-packed | p99 | 8.50 | 16.80 | +8.30 | +97.65 |
| High-packed | frameMean | 8.33 | 8.58 | +0.24 | +2.91 |
| High-packed | submitP95 | 4.90 | 8.50 | +3.60 | +73.47 |
| High-packed | gpuP95 | 6.15 | 6.94 | +0.79 | +12.86 |
| High-packed | calls | 1371.00 | 871.00 | -500.00 | -36.47 |
| High-packed | triangles | 4057676.00 | 1871920.00 | -2185756.00 | -53.87 |
| High-packed | heapMiB | 13.34 | 14.91 | +1.57 | +11.76 |
| High-packed | backingMiB | 111.59 | 123.72 | +12.14 | +10.88 |
| High-packed | geometries | 238.00 | 351.00 | +113.00 | +47.48 |
| High-packed | textures | 50.00 | 68.00 | +18.00 | +36.00 |
| High-packed | programs | 44.00 | 58.00 | +14.00 | +31.82 |
| High-range | p50 | 8.30 | 8.30 | +0.00 | +0.00 |
| High-range | p95 | 8.40 | 8.60 | +0.20 | +2.38 |
| High-range | p99 | 8.50 | 9.80 | +1.30 | +15.29 |
| High-range | frameMean | 8.33 | 8.37 | +0.03 | +0.42 |
| High-range | submitP95 | 3.80 | 7.50 | +3.70 | +97.37 |
| High-range | gpuP95 | 5.92 | 6.98 | +1.06 | +17.97 |
| High-range | calls | 1171.00 | 791.00 | -380.00 | -32.45 |
| High-range | triangles | 3373400.00 | 1792426.00 | -1580974.00 | -46.87 |
| High-range | heapMiB | 12.76 | 14.57 | +1.81 | +14.20 |
| High-range | backingMiB | 111.58 | 123.70 | +12.12 | +10.87 |
| High-range | geometries | 234.00 | 346.00 | +112.00 | +47.86 |
| High-range | textures | 50.00 | 68.00 | +18.00 | +36.00 |
| High-range | programs | 44.00 | 58.00 | +14.00 | +31.82 |
| High-teardown | heapMiB | 11.95 | 13.41 | +1.46 | +12.21 |
| High-teardown | backingMiB | 111.57 | 123.60 | +12.03 | +10.78 |
| High-teardown | geometries | 214.00 | 284.00 | +70.00 | +32.71 |
| High-teardown | textures | 50.00 | 65.00 | +15.00 | +30.00 |
| High-teardown | programs | 42.00 | 57.00 | +15.00 | +35.71 |
| High-teardown | liveHeapMiB | 12.97 | 14.29 | +1.32 | +10.18 |
| High-teardown | liveBackingMiB | 111.59 | 124.21 | +12.63 | +11.32 |
| High-teardown | replaceP95 | 3.30 | 8.50 | +5.20 | +157.58 |

## Alerts

- Lean-packed.submitP95: 3.40 -> 5.10
- Lean-packed.geometries: 236.00 -> 309.00
- Lean-packed.textures: 43.00 -> 60.00
- Lean-packed.programs: 28.00 -> 38.00
- Lean-range.p95: 8.50 -> 24.90
- Lean-range.p99: 8.50 -> 100.20
- Lean-range.frameMean: 8.33 -> 11.25
- Lean-range.submitP95: 2.40 -> 3.90
- Lean-range.gpuP95: 4.82 -> 7.17
- Lean-range.geometries: 228.00 -> 300.00
- Lean-range.textures: 43.00 -> 60.00
- Lean-range.programs: 28.00 -> 38.00
- Lean-teardown.geometries: 212.00 -> 283.00
- Lean-teardown.textures: 43.00 -> 58.00
- Lean-teardown.programs: 26.00 -> 37.00
- High-packed.p99: 8.50 -> 16.80
- High-packed.submitP95: 4.90 -> 8.50
- High-packed.geometries: 238.00 -> 351.00
- High-packed.textures: 50.00 -> 68.00
- High-packed.programs: 44.00 -> 58.00
- High-range.submitP95: 3.80 -> 7.50
- High-range.gpuP95: 5.92 -> 6.98
- High-range.geometries: 234.00 -> 346.00
- High-range.textures: 50.00 -> 68.00
- High-range.programs: 44.00 -> 58.00
- High-teardown.geometries: 214.00 -> 284.00
- High-teardown.textures: 50.00 -> 65.00
- High-teardown.programs: 42.00 -> 57.00

See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.
