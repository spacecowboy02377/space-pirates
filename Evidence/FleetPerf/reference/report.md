# FleetPerf · reference

**Reference only — not an LOD comparison**

Flight Test, Chromium 159.0.8154.113 · ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 (0x00002216) Direct3D11 vs_5_0 ps_5_0, D3D11) · 2026-12-29T08:55:36.475Z

Input: `Evidence\FleetPerf\reference-src` · stage assets: `Builds\Playtest\Flight` · detail check: full.

Flight JS SHA-256: `f7997a953c1e50b8b50597c7ac28d807c3dd55295dfbcb6c1a8ee82820320d40`  
Offline .NET packet tape SHA-256: `1b157a0bd094794e8302f319c1778dfa2e98b49305aac0434469479525888897`

Single page, 1280×720 CSS px, DPR 1. 12 undocked crews × 12 berths, four designs. 2 windows × 120 measured draws per case; 40 warm-up draws per window. 1 real 30 Hz game tick per two draws, not realtime multiplayer. HUD, effects and silent audio processing on.

## Frame pacing and work

All times in ms. Wall intervals run from one real animation callback to the next (including scheduling and GPU backpressure); submit includes snapshot delivery + game frame, not GPU completion. GPU p95 uses asynchronous timer queries only when available; — means unavailable. No outlier trimming.

| Case | n | FPS | Mean | p50 | p95 | p99 | Max | >33 / >50 / >100 | Submit p95 | GPU p95 (n) | Calls p50 | Tris p50 | Shots min–max |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.json) | 240 | 117.54 | 8.51 | 8.30 | 8.40 | 8.50 | 57.10 | 1 / 1 / 0 | 3.40 | 5.07 (30) | 648 | 1913260 | 35–53 |
| [Lean-range](Lean-range.json) | 240 | 120.01 | 8.33 | 8.30 | 8.50 | 8.50 | 8.60 | 0 / 0 / 0 | 2.40 | 4.82 (30) | 458 | 1308688 | 29–45 |
| [High-packed](High-packed.json) | 240 | 120.00 | 8.33 | 8.30 | 8.40 | 8.50 | 8.50 | 0 / 0 / 0 | 4.90 | 6.15 (30) | 1371 | 4057676 | 35–53 |
| [High-range](High-range.json) | 240 | 120.00 | 8.33 | 8.30 | 8.40 | 8.50 | 8.50 | 0 / 0 / 0 | 3.80 | 5.92 (30) | 1171 | 3373400 | 29–45 |

## Field proof and retained memory

PNG links are unannotated framebuffers. Per-vessel audits before and after each timed window use projected centres, named damage sections, actual main-camera triangle submissions and WebGL depth-pass queries. Renderer totals above include additional passes. Memory is CDP post-GC JS and backing storage, not process RAM or VRAM. Counts are Three.js renderer resources.

| Case | Actual buffer | Shadows | Visible / loaded | Full / LOD | Near / distant | JS MiB | Backing MiB | Geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Lean-packed](Lean-packed.png) | 1280×720 | Off | 12 / 12 | 12 / 0 | 3 / 8 | 11.16 | 111.58 | 236 / 43 / 28 |
| [Lean-range](Lean-range.png) | 1280×720 | Off | 8 / 8 | 8 / 0 | 3 / 4 | 10.55 | 111.57 | 228 / 43 / 28 |
| [High-packed](High-packed.png) | 1280×720 | 1536×1536 | 12 / 12 | 12 / 0 | 3 / 8 | 13.34 | 111.59 | 238 / 50 / 44 |
| [High-range](High-range.png) | 1280×720 | 1536×1536 | 10 / 10 | 10 / 0 | 3 / 6 | 12.76 | 111.58 | 234 / 50 / 44 |

## Loss, relaunch and teardown

Each cycle destroys all 12 ships via World.Hit, advances the rescue clock, uses World.Act("relaunch") and renders the replacements, then leaves and calls Ocean.reset. Each row is after GC. Empty-state growth excludes the initial cache warm-up.

| Quality | Cycle | Old IDs removed | Replacements drawn | JS live → empty MiB | Backing live → empty MiB | Empty geom / tex / programs |
|---|---:|---:|---:|---:|---:|---:|
| Lean | 1 | 12 | 12 | 10.80 → 9.98 | 111.58 → 111.57 | 212 / 43 / 26 |
| Lean | 2 | 12 | 12 | 10.82 → 10.00 | 111.58 → 111.57 | 212 / 43 / 26 |
| Lean | 3 | 12 | 12 | 10.89 → 10.02 | 111.58 → 111.57 | 212 / 43 / 26 |
| Lean | 4 | 12 | 12 | 10.97 → 10.14 | 111.58 → 111.57 | 212 / 43 / 26 |
| Lean | 5 | 12 | 12 | 10.97 → 10.15 | 111.58 → 111.57 | 212 / 43 / 26 |
| High | 1 | 12 | 12 | 12.92 → 11.90 | 111.59 → 111.57 | 214 / 50 / 42 |
| High | 2 | 12 | 12 | 12.94 → 11.92 | 111.59 → 111.57 | 214 / 50 / 42 |
| High | 3 | 12 | 12 | 12.94 → 11.93 | 111.59 → 111.57 | 214 / 50 / 42 |
| High | 4 | 12 | 12 | 12.95 → 11.93 | 111.59 → 111.57 | 214 / 50 / 42 |
| High | 5 | 12 | 12 | 12.97 → 11.95 | 111.59 → 111.57 | 214 / 50 / 42 |

See [result.json](result.json) for exact measurements, checks, browser capabilities, asset hashes and per-hull evidence. No simulation, transport or Unity performance is inferred.
