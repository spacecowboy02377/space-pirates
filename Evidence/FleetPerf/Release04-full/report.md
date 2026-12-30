# FleetPerf · Release04-full

**Reference only — not an LOD comparison**

Flight Test, Chromium 159.0.8154.113 · ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11) · 2026-12-29T15:12:12.938Z

Input: `Evidence\Release04\Full` · stage assets: `Evidence\Builds\Stage-Release04B\Flight` · detail check: full.

Flight JS SHA-256: `386c35bdff6849efd8d7f0f7ecf2e5bb8f8f1e4e9ee09fe98f289dbd9b2a3154`  
Offline .NET packet tape SHA-256: `d8f8d90cd0036c1ecdcd31a99eafd1a52a52c86fda577541b8215ddffd971912`

Single page, 1280×720 CSS px, DPR 1. 12 undocked crews × 12 berths, four designs. 2 windows × 120 measured draws per case; 40 warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.

## Frame pacing and work

All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.

| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.json) | 240 | 120.02 | 8.33 | 8.30 | 8.50 | 8.50 | 8.60 | 0 / 0 / 0 | 2.80 | 5.14 (30) | 673 | 1967010 | 30–52 |
| [Lean-range](Lean-range.json) | 240 | 120.01 | 8.33 | 8.30 | 8.50 | 8.50 | 8.50 | 0 / 0 / 0 | 2.40 | 2.50 (30) | 459 | 1342438 | 27–43 |
| [High-packed](High-packed.json) | 240 | 120.00 | 8.33 | 8.30 | 8.40 | 8.50 | 8.50 | 0 / 0 / 0 | 4.00 | 5.20 (30) | 1371 | 4186228 | 30–52 |
| [High-range](High-range.json) | 240 | 120.01 | 8.33 | 8.30 | 8.50 | 8.50 | 8.50 | 0 / 0 / 0 | 3.70 | 6.13 (30) | 1163 | 3482920 | 27–43 |

## Field proof and retained memory

PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.

| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.png) | 1280×720 | Off | 12 / 12 | 12 / 0 | 3 / 8 | 13.12 | 122.00 | 264 / 38 / 38 |
| [Lean-range](Lean-range.png) | 1280×720 | Off | 8 / 8 | 8 / 0 | 3 / 4 | 12.64 | 121.98 | 255 / 38 / 38 |
| [High-packed](High-packed.png) | 1280×720 | 1536×1536 | 12 / 12 | 12 / 0 | 3 / 8 | 15.42 | 122.28 | 286 / 46 / 58 |
| [High-range](High-range.png) | 1280×720 | 1536×1536 | 10 / 10 | 10 / 0 | 3 / 6 | 14.92 | 122.26 | 281 / 46 / 58 |

## Loss, relaunch and teardown

Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.

| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|
| Lean | 1 | 12 | 12 | 12.85 → 11.02 | 122.49 → 120.14 | 218 / 36 / 37 |
| Lean | 2 | 12 | 12 | 12.90 → 11.08 | 122.49 → 120.14 | 218 / 36 / 37 |
| Lean | 3 | 12 | 12 | 13.03 → 11.18 | 122.49 → 120.14 | 218 / 36 / 37 |
| Lean | 4 | 12 | 12 | 13.04 → 11.22 | 122.49 → 120.14 | 218 / 36 / 37 |
| Lean | 5 | 12 | 12 | 13.06 → 11.26 | 122.49 → 120.14 | 218 / 36 / 37 |
| High | 1 | 12 | 12 | 14.76 → 11.90 | 122.78 → 120.14 | 219 / 43 / 57 |
| High | 2 | 12 | 12 | 14.76 → 11.91 | 122.78 → 120.14 | 219 / 43 / 57 |
| High | 3 | 12 | 12 | 14.82 → 11.97 | 122.78 → 120.14 | 219 / 43 / 57 |
| High | 4 | 12 | 12 | 14.78 → 11.93 | 122.78 → 120.14 | 219 / 43 / 57 |
| High | 5 | 12 | 12 | 14.80 → 11.95 | 122.78 → 120.14 | 219 / 43 / 57 |

See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.
