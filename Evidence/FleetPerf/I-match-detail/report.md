# FleetPerf · I-match-detail

**Reference only — not an LOD comparison**

Flight Test, Chromium 159.0.8154.113 · ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11) · 2026-12-29T09:45:03.256Z

Input: `Playtest\QA-LOD-Detail` · stage assets: `Evidence\Builds\Stage-I\Flight` · detail check: full.

Flight JS SHA-256: `00bb57addf005605e531a042a3db11e520e9228d1ce7d42a5b608b86cd561551`  
Offline .NET packet tape SHA-256: `97f59fac64f1d2a500cc4c14b1ca61ead2455c725b71dbfb1644e624818e3fcd`

Single page, 1280×720 CSS px, DPR 1. 12 undocked crews × 12 berths, four designs. 2 windows × 120 measured draws per case; 40 warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.

## Frame pacing and work

All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.

| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.json) | 240 | 114.73 | 8.72 | 8.30 | 8.50 | 8.70 | 99.30 | 1 / 1 / 0 | 4.40 | 4.62 (30) | 673 | 1967648 | 35–53 |
| [Lean-range](Lean-range.json) | 240 | 120.01 | 8.33 | 8.30 | 8.50 | 8.60 | 8.70 | 0 / 0 / 0 | 4.10 | 4.56 (30) | 459 | 1343724 | 29–45 |
| [High-packed](High-packed.json) | 240 | 118.30 | 8.45 | 8.30 | 10.40 | 11.80 | 21.90 | 0 / 0 / 0 | 9.30 | 8.43 (30) | 1371 | 4188516 | 35–53 |
| [High-range](High-range.json) | 240 | 120.01 | 8.33 | 8.30 | 8.80 | 10.20 | 11.10 | 0 / 0 / 0 | 7.90 | 7.12 (30) | 1163 | 3483914 | 29–45 |

## Field proof and retained memory

PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.

| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.png) | 1280×720 | Off | 12 / 12 | 12 / 0 | 3 / 8 | 12.84 | 121.22 | 264 / 47 / 38 |
| [Lean-range](Lean-range.png) | 1280×720 | Off | 8 / 8 | 8 / 0 | 3 / 4 | 12.31 | 121.19 | 255 / 47 / 38 |
| [High-packed](High-packed.png) | 1280×720 | 1536×1536 | 12 / 12 | 12 / 0 | 3 / 8 | 15.15 | 121.50 | 286 / 55 / 58 |
| [High-range](High-range.png) | 1280×720 | 1536×1536 | 10 / 10 | 10 / 0 | 3 / 6 | 14.66 | 121.48 | 281 / 55 / 58 |

## Loss, relaunch and teardown

Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.

| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|
| Lean | 1 | 12 | 12 | 12.54 → 11.74 | 121.71 → 121.37 | 218 / 45 / 37 |
| Lean | 2 | 12 | 12 | 12.59 → 11.81 | 121.71 → 121.37 | 218 / 45 / 37 |
| Lean | 3 | 12 | 12 | 12.73 → 11.90 | 121.71 → 121.37 | 218 / 45 / 37 |
| Lean | 4 | 12 | 12 | 12.75 → 11.96 | 121.71 → 121.37 | 218 / 45 / 37 |
| Lean | 5 | 12 | 12 | 12.77 → 11.98 | 121.71 → 121.37 | 218 / 45 / 37 |
| High | 1 | 12 | 12 | 14.52 → 13.58 | 121.99 → 121.37 | 219 / 52 / 57 |
| High | 2 | 12 | 12 | 14.52 → 13.59 | 121.99 → 121.37 | 219 / 52 / 57 |
| High | 3 | 12 | 12 | 14.57 → 13.64 | 121.99 → 121.37 | 219 / 52 / 57 |
| High | 4 | 12 | 12 | 14.53 → 13.60 | 121.99 → 121.37 | 219 / 52 / 57 |
| High | 5 | 12 | 12 | 14.55 → 13.62 | 121.99 → 121.37 | 219 / 52 / 57 |

See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.
