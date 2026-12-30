# FleetPerf · H-preflight

**INVALID / review warnings**

Flight Test, Chromium 159.0.8154.113 · ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11) · 2026-12-29T09:29:28.472Z

Input: `Evidence\Builds\Stage-H\Flight` · stage assets: `Evidence\Builds\Stage-H\Flight` · detail check: lod.

Flight JS SHA-256: `41298de7c7625359dfee184c79535de61c8c29f0451480903b8e7fb2dc2b7604`  
Offline .NET packet tape SHA-256: `1b157a0bd094794e8302f319c1778dfa2e98b49305aac0434469479525888897`

Single page, 1280×720 CSS px, DPR 1. 12 undocked crews × 12 berths, four designs. 2 windows × 120 measured draws per case; 40 warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.

## Frame pacing and work

All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.

| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.json) | 240 | 112.95 | 8.85 | 8.30 | 8.50 | 21.60 | 99.70 | 2 / 1 / 0 | 4.40 | 5.62 (30) | 712 | 1977304 | 35–53 |
| [Lean-range](Lean-range.json) | 240 | 120.00 | 8.33 | 8.30 | 8.40 | 8.50 | 8.60 | 0 / 0 / 0 | 2.50 | 4.39 (30) | 497 | 1351954 | 29–45 |
| [High-packed](High-packed.json) | 240 | 120.01 | 8.33 | 8.30 | 8.50 | 8.50 | 8.70 | 0 / 0 / 0 | 4.90 | 5.88 (30) | 1446 | 4195354 | 35–53 |
| [High-range](High-range.json) | 240 | 120.00 | 8.33 | 8.30 | 8.50 | 8.50 | 8.70 | 0 / 0 / 0 | 4.10 | 5.98 (30) | 1232 | 3490898 | 29–45 |

## Field proof and retained memory

PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.

| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.png) | 1280×720 | Off | 12 / 12 | 12 / 0 | 3 / 8 | 11.88 | 118.02 | 240 / 43 / 33 |
| [Lean-range](Lean-range.png) | 1280×720 | Off | 8 / 8 | 8 / 0 | 3 / 4 | 11.40 | 118.01 | 232 / 43 / 33 |
| [High-packed](High-packed.png) | 1280×720 | 1536×1536 | 12 / 12 | 12 / 0 | 3 / 8 | 14.05 | 118.02 | 242 / 50 / 51 |
| [High-range](High-range.png) | 1280×720 | 1536×1536 | 10 / 10 | 10 / 0 | 3 / 6 | 13.50 | 118.01 | 238 / 50 / 51 |

## Loss, relaunch and teardown

Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.

| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|
| Lean | 1 | 12 | 12 | 11.56 → 10.88 | 118.52 → 118.51 | 215 / 42 / 31 |
| Lean | 2 | 12 | 12 | 11.60 → 10.91 | 118.52 → 118.51 | 215 / 42 / 31 |
| Lean | 3 | 12 | 12 | 11.72 → 10.99 | 118.52 → 118.51 | 215 / 42 / 31 |
| Lean | 4 | 12 | 12 | 11.74 → 11.04 | 118.52 → 118.51 | 215 / 42 / 31 |
| Lean | 5 | 12 | 12 | 11.75 → 11.06 | 118.52 → 118.51 | 215 / 42 / 31 |
| High | 1 | 12 | 12 | 13.43 → 12.60 | 118.52 → 118.51 | 217 / 49 / 49 |
| High | 2 | 12 | 12 | 13.45 → 12.62 | 118.52 → 118.51 | 217 / 49 / 49 |
| High | 3 | 12 | 12 | 13.50 → 12.67 | 118.52 → 118.51 | 217 / 49 / 49 |
| High | 4 | 12 | 12 | 13.47 → 12.64 | 118.52 → 118.51 | 217 / 49 / 49 |
| High | 5 | 12 | 12 | 13.48 → 12.65 | 118.52 → 118.51 | 217 / 49 / 49 |

## Before / after

Reference: `Evidence\FleetPerf\reference`. Signed change = candidate minus reference. Positive work/time/memory deltas cost more. **Invalid capture: do not interpret performance.**

| Case | Metric | Before | After | Change | % |
|---|---|---:|---:|---:|---:|
| Lean-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| Lean-packed | p95 | 8.40 | 8.50 | +0.10 | +1.19 |
| Lean-packed | p99 | 8.50 | 21.60 | +13.10 | +154.12 |
| Lean-packed | frameMean | 8.51 | 8.85 | +0.35 | +4.07 |
| Lean-packed | submitP95 | 3.40 | 4.40 | +1.00 | +29.41 |
| Lean-packed | gpuP95 | 5.07 | 5.62 | +0.55 | +10.86 |
| Lean-packed | calls | 648.00 | 712.00 | +64.00 | +9.88 |
| Lean-packed | triangles | 1913260.00 | 1977304.00 | +64044.00 | +3.35 |
| Lean-packed | heapMiB | 11.16 | 11.88 | +0.72 | +6.45 |
| Lean-packed | backingMiB | 111.58 | 118.02 | +6.43 | +5.76 |
| Lean-packed | geometries | 236.00 | 240.00 | +4.00 | +1.69 |
| Lean-packed | textures | 43.00 | 43.00 | 0.00 | 0.00 |
| Lean-packed | programs | 28.00 | 33.00 | +5.00 | +17.86 |
| Lean-range | p50 | 8.30 | 8.30 | +0.00 | +0.00 |
| Lean-range | p95 | 8.50 | 8.40 | -0.10 | -1.18 |
| Lean-range | p99 | 8.50 | 8.50 | 0.00 | 0.00 |
| Lean-range | frameMean | 8.33 | 8.33 | +0.00 | +0.01 |
| Lean-range | submitP95 | 2.40 | 2.50 | +0.10 | +4.17 |
| Lean-range | gpuP95 | 4.82 | 4.39 | -0.43 | -8.92 |
| Lean-range | calls | 458.00 | 497.00 | +39.00 | +8.52 |
| Lean-range | triangles | 1308688.00 | 1351954.00 | +43266.00 | +3.31 |
| Lean-range | heapMiB | 10.55 | 11.40 | +0.85 | +8.08 |
| Lean-range | backingMiB | 111.57 | 118.01 | +6.43 | +5.76 |
| Lean-range | geometries | 228.00 | 232.00 | +4.00 | +1.75 |
| Lean-range | textures | 43.00 | 43.00 | 0.00 | 0.00 |
| Lean-range | programs | 28.00 | 33.00 | +5.00 | +17.86 |
| Lean-teardown | heapMiB | 10.15 | 11.06 | +0.91 | +8.97 |
| Lean-teardown | backingMiB | 111.57 | 118.51 | +6.94 | +6.22 |
| Lean-teardown | geometries | 212.00 | 215.00 | +3.00 | +1.42 |
| Lean-teardown | textures | 43.00 | 42.00 | -1.00 | -2.33 |
| Lean-teardown | programs | 26.00 | 31.00 | +5.00 | +19.23 |
| Lean-teardown | liveHeapMiB | 10.97 | 11.75 | +0.78 | +7.10 |
| Lean-teardown | liveBackingMiB | 111.58 | 118.52 | +6.94 | +6.22 |
| Lean-teardown | replaceP95 | 5.50 | 3.90 | -1.60 | -29.09 |
| High-packed | p50 | 8.30 | 8.30 | 0.00 | 0.00 |
| High-packed | p95 | 8.40 | 8.50 | +0.10 | +1.19 |
| High-packed | p99 | 8.50 | 8.50 | 0.00 | 0.00 |
| High-packed | frameMean | 8.33 | 8.33 | -0.00 | -0.01 |
| High-packed | submitP95 | 4.90 | 4.90 | +0.00 | +0.00 |
| High-packed | gpuP95 | 6.15 | 5.88 | -0.27 | -4.35 |
| High-packed | calls | 1371.00 | 1446.00 | +75.00 | +5.47 |
| High-packed | triangles | 4057676.00 | 4195354.00 | +137678.00 | +3.39 |
| High-packed | heapMiB | 13.34 | 14.05 | +0.71 | +5.30 |
| High-packed | backingMiB | 111.59 | 118.02 | +6.43 | +5.76 |
| High-packed | geometries | 238.00 | 242.00 | +4.00 | +1.68 |
| High-packed | textures | 50.00 | 50.00 | 0.00 | 0.00 |
| High-packed | programs | 44.00 | 51.00 | +7.00 | +15.91 |
| High-range | p50 | 8.30 | 8.30 | +0.00 | +0.00 |
| High-range | p95 | 8.40 | 8.50 | +0.10 | +1.19 |
| High-range | p99 | 8.50 | 8.50 | 0.00 | 0.00 |
| High-range | frameMean | 8.33 | 8.33 | 0.00 | 0.00 |
| High-range | submitP95 | 3.80 | 4.10 | +0.30 | +7.89 |
| High-range | gpuP95 | 5.92 | 5.98 | +0.06 | +0.97 |
| High-range | calls | 1171.00 | 1232.00 | +61.00 | +5.21 |
| High-range | triangles | 3373400.00 | 3490898.00 | +117498.00 | +3.48 |
| High-range | heapMiB | 12.76 | 13.50 | +0.74 | +5.82 |
| High-range | backingMiB | 111.58 | 118.01 | +6.43 | +5.76 |
| High-range | geometries | 234.00 | 238.00 | +4.00 | +1.71 |
| High-range | textures | 50.00 | 50.00 | 0.00 | 0.00 |
| High-range | programs | 44.00 | 51.00 | +7.00 | +15.91 |
| High-teardown | heapMiB | 11.95 | 12.65 | +0.70 | +5.83 |
| High-teardown | backingMiB | 111.57 | 118.51 | +6.94 | +6.22 |
| High-teardown | geometries | 214.00 | 217.00 | +3.00 | +1.40 |
| High-teardown | textures | 50.00 | 49.00 | -1.00 | -2.00 |
| High-teardown | programs | 42.00 | 49.00 | +7.00 | +16.67 |
| High-teardown | liveHeapMiB | 12.97 | 13.48 | +0.51 | +3.96 |
| High-teardown | liveBackingMiB | 111.59 | 118.52 | +6.94 | +6.22 |
| High-teardown | replaceP95 | 3.30 | 3.30 | -0.00 | -0.00 |

## Alerts

- Lean-packed: LOD expected for #37 at 495.4 m
- Lean-packed: LOD expected for #38 at 561.5 m
- Lean-packed: LOD expected for #39 at 506.2 m
- Lean-packed: LOD expected for #40 at 460.8 m
- Lean-packed: LOD expected for #41 at 432.0 m
- Lean-packed: LOD expected for #42 at 416.5 m
- Lean-packed: LOD expected for #43 at 438.4 m
- Lean-packed: LOD expected for #44 at 458.7 m
- Lean-packed: LOD expected for #37 at 496.6 m
- Lean-packed: LOD expected for #38 at 560.9 m
- Lean-packed: LOD expected for #39 at 506.1 m
- Lean-packed: LOD expected for #41 at 432.5 m
- Lean-packed: LOD expected for #42 at 416.4 m
- Lean-packed: LOD expected for #43 at 438.3 m
- Lean-packed: LOD expected for #44 at 459.2 m
- Lean-packed: LOD expected for #38 at 561.0 m
- Lean-range: LOD expected for #37 at 495.4 m
- Lean-range: LOD expected for #38 at 561.5 m
- Lean-range: LOD expected for #39 at 506.2 m
- Lean-range: LOD expected for #40 at 460.8 m
- Lean-range: LOD expected for #37 at 496.6 m
- Lean-range: LOD expected for #38 at 560.9 m
- Lean-range: LOD expected for #39 at 506.1 m
- Lean-teardown: LOD expected for #101 at 495.4 m
- Lean-teardown: LOD expected for #103 at 561.4 m
- Lean-teardown: LOD expected for #105 at 506.3 m
- Lean-teardown: LOD expected for #107 at 460.7 m
- Lean-teardown: LOD expected for #109 at 432.0 m
- Lean-teardown: LOD expected for #111 at 416.4 m
- Lean-teardown: LOD expected for #113 at 438.5 m
- Lean-teardown: LOD expected for #115 at 458.6 m
- Lean-teardown: LOD expected for #173 at 495.4 m
- Lean-teardown: LOD expected for #175 at 561.4 m
- Lean-teardown: LOD expected for #177 at 506.3 m
- Lean-teardown: LOD expected for #179 at 460.7 m
- Lean-teardown: LOD expected for #181 at 432.0 m
- Lean-teardown: LOD expected for #183 at 416.4 m
- Lean-teardown: LOD expected for #185 at 438.5 m
- Lean-teardown: LOD expected for #187 at 458.6 m
- Lean-teardown: LOD expected for #245 at 495.4 m
- Lean-teardown: LOD expected for #247 at 561.4 m
- Lean-teardown: LOD expected for #249 at 506.3 m
- Lean-teardown: LOD expected for #251 at 460.7 m
- Lean-teardown: LOD expected for #253 at 432.0 m
- Lean-teardown: LOD expected for #255 at 416.4 m
- Lean-teardown: LOD expected for #257 at 438.5 m
- Lean-teardown: LOD expected for #259 at 458.6 m
- Lean-teardown: LOD expected for #317 at 495.4 m
- Lean-teardown: LOD expected for #319 at 561.4 m
- Lean-teardown: LOD expected for #321 at 506.3 m
- Lean-teardown: LOD expected for #323 at 460.7 m
- Lean-teardown: LOD expected for #325 at 432.0 m
- Lean-teardown: LOD expected for #327 at 416.4 m
- Lean-teardown: LOD expected for #329 at 438.5 m
- Lean-teardown: LOD expected for #331 at 458.6 m
- Lean-teardown: LOD expected for #389 at 495.4 m
- Lean-teardown: LOD expected for #391 at 561.4 m
- Lean-teardown: LOD expected for #393 at 506.3 m
- Lean-teardown: LOD expected for #395 at 460.7 m
- Lean-teardown: LOD expected for #397 at 432.0 m
- Lean-teardown: LOD expected for #399 at 416.4 m
- Lean-teardown: LOD expected for #401 at 438.5 m
- Lean-teardown: LOD expected for #403 at 458.6 m
- High-packed: LOD expected for #37 at 495.4 m
- High-packed: LOD expected for #38 at 561.5 m
- High-packed: LOD expected for #39 at 506.2 m
- High-packed: LOD expected for #40 at 460.8 m
- High-packed: LOD expected for #41 at 432.0 m
- High-packed: LOD expected for #42 at 416.5 m
- High-packed: LOD expected for #43 at 438.4 m
- High-packed: LOD expected for #44 at 458.7 m
- High-packed: LOD expected for #37 at 496.5 m
- High-packed: LOD expected for #38 at 561.0 m
- High-packed: LOD expected for #39 at 506.1 m
- High-packed: LOD expected for #41 at 432.5 m
- High-packed: LOD expected for #42 at 416.4 m
- High-packed: LOD expected for #43 at 438.3 m
- High-packed: LOD expected for #44 at 459.2 m
- High-range: LOD expected for #37 at 495.4 m
- High-range: LOD expected for #38 at 561.5 m
- High-range: LOD expected for #39 at 506.2 m
- High-range: LOD expected for #40 at 460.8 m
- High-range: LOD expected for #41 at 825.3 m
- High-range: LOD expected for #42 at 825.3 m
- High-range: LOD expected for #37 at 496.6 m
- High-range: LOD expected for #38 at 560.9 m
- High-range: LOD expected for #39 at 506.1 m
- High-range: LOD expected for #41 at 825.7 m
- High-range: LOD expected for #42 at 825.2 m
- High-teardown: LOD expected for #101 at 495.4 m
- High-teardown: LOD expected for #103 at 561.4 m
- High-teardown: LOD expected for #105 at 506.3 m
- High-teardown: LOD expected for #107 at 460.7 m
- High-teardown: LOD expected for #109 at 432.0 m
- High-teardown: LOD expected for #111 at 416.4 m
- High-teardown: LOD expected for #113 at 438.5 m
- High-teardown: LOD expected for #115 at 458.6 m
- High-teardown: LOD expected for #173 at 495.4 m
- High-teardown: LOD expected for #175 at 561.4 m
- High-teardown: LOD expected for #177 at 506.3 m
- High-teardown: LOD expected for #179 at 460.7 m
- High-teardown: LOD expected for #181 at 432.0 m
- High-teardown: LOD expected for #183 at 416.4 m
- High-teardown: LOD expected for #185 at 438.5 m
- High-teardown: LOD expected for #187 at 458.6 m
- High-teardown: LOD expected for #245 at 495.4 m
- High-teardown: LOD expected for #247 at 561.4 m
- High-teardown: LOD expected for #249 at 506.3 m
- High-teardown: LOD expected for #251 at 460.7 m
- High-teardown: LOD expected for #253 at 432.0 m
- High-teardown: LOD expected for #255 at 416.4 m
- High-teardown: LOD expected for #257 at 438.5 m
- High-teardown: LOD expected for #259 at 458.6 m
- High-teardown: LOD expected for #317 at 495.4 m
- High-teardown: LOD expected for #319 at 561.4 m
- High-teardown: LOD expected for #321 at 506.3 m
- High-teardown: LOD expected for #323 at 460.7 m
- High-teardown: LOD expected for #325 at 432.0 m
- High-teardown: LOD expected for #327 at 416.4 m
- High-teardown: LOD expected for #329 at 438.5 m
- High-teardown: LOD expected for #331 at 458.6 m
- High-teardown: LOD expected for #389 at 495.4 m
- High-teardown: LOD expected for #391 at 561.4 m
- High-teardown: LOD expected for #393 at 506.3 m
- High-teardown: LOD expected for #395 at 460.7 m
- High-teardown: LOD expected for #397 at 432.0 m
- High-teardown: LOD expected for #399 at 416.4 m
- High-teardown: LOD expected for #401 at 438.5 m
- High-teardown: LOD expected for #403 at 458.6 m
- Lean-packed.p99: 8.50 -> 21.60
- High-packed.programs: 44.00 -> 51.00
- High-range.programs: 44.00 -> 51.00
- High-teardown.programs: 42.00 -> 49.00

See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.
