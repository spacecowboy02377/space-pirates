# 31 · Flight / mid-voyage WebGL context recovery

**Partial recovery on Stage-J.** All four stock restores returned to the same playable voyage without a reload, but all four lost image-based environment lighting. Sail, hull, stone and crystal draws sampled a black **1×1** `envMap` instead of the original **1536×2048 RGBA16F** light probe. The visible sky, direct lights and surface textures still rendered; a screenshot or a `webglcontextrestored` event alone would miss this. There was no console or GL error to flag it.

[Visual proof](proof.png) · [Reproduction and measurement](../../Tests/RenderRecovery/README.md) · [Suggested diff, not applied](../../Tests/RenderRecovery/probe-refresh.diff)

| Recording | Clock | Host frames before → after 1 → after 2 | Environment width | Result |
|---|---|---|---|---|
| [Stage-J](stock/result.json) | Real | 289 → 542 → 809 | 1536 → 1 → 1 | Lighting failure only |
| [Listener trial](listener/result.json) | Real | 240 → 506 → 814 | 1536 → 1536 → 1536 | Pass |
| [Stage-J optics control](stock-optics/result.json) | Sample deltas fixed | 277 → 550 → 841 | 1536 → 1 → 1 | Lighting failure only |
| [Listener optics control](listener-optics/result.json) | Sample deltas fixed | 240 → 507 → 799 | 1536 → 1536 → 1536 | Pass |

## What recovered

- **Game / HUD / input:** one real .NET solo session, one socket, one launch per recording; no disconnect, reset or signal-loss screen. Keelwing flew to Iron · 2 before testing. While WebGL was lost, the 3D image blanked, HUD, radar and target marker remained, and host ticks advanced (stock 381→388 and 639→657). Both restored views kept the ship and target. H opened Repairs, a click closed it, W down/up produced movement and neutral commands, sail percentage and authoritative throttle rose, and C braked back to zero.
- **Textures:** representative bound albedo patches reappeared on fresh GL texture IDs with identical SHA-256 prefixes: sail `58038ce70a7b`, metal hull `58d0f44ff835`, breccia `d3cfc9e0b337`, crystal `d70ec5eb8354`. Sail and metal normal and packed roughness patches matched too. Stone and crystal shared their correct bump and emissive maps respectively. These are rendered-material checks, not download checks.
- **Postprocessing:** HDR colour and depth fed the temporal pass. The next frame read the prior output texture with matching texels. The nonempty 240×135 glow and temporal output reached the on-screen resolve. Slow real SwiftShader frames correctly set hold and shutter to zero. Separate `--optics` runs pinned only the two sampled animation deltas per observation to 1/60 s, without changing host time. Both restored pairs had active temporal hold, shutter ≈0.30 and moving geometry writing nonzero velocity vectors into the texture sampled by the pass.

## Cause and narrow correction

`Playtest/src/assets.js` bakes `yard.ibl` once from the retained HDR sky via `firmament.js::illuminate`. `firmament()` sets `scene.environment` to that render target's texture. Three restores its GL renderer and reuploads CPU-backed images, but cannot repopulate this generated texture from an image. `Ocean.bind()` has no rebake listener. The stale target resolves to Three's empty fallback; each stock JSON's 16 failed checks are repeated observations of **one defect** (four materials, two sampled frames, two restorations).

The suggested `stage.js` listener runs after Three's own restore handler, rebakes from `yard.sky` and rebinds `scene.environment`. It does not reset the ship, reload assets or alter input. `git apply --check` passed. Only the listener was translated to the staged symbol names and served to the isolated trial page. All four trial restores regenerated the pre-loss probe centre-patch SHA-256 `43c7fbc7f231bdc7de4a0de56b71b1256b16f066cbdf10c77ae6bf5f3dbfd465` on new texture IDs. **No source or build was patched.**

## Scope and artifacts

Chrome 159.0.8154.113, headless ANGLE SwiftShader, 960×540, High, solo Free sail hull 02. Browser-generated `WEBGL_lose_context` events on that page's `#sky` only. Muted, no mic, no remote requests or real-device changes. Each run used its own disposable `--saves` and Stage-J host at `127.0.0.1:39463`; cleanup and port release verified. This is not a hardware benchmark, startup/missing-file test, or coverage of all hulls/quality modes. The host and stock bundle hashes were unchanged; delivered bundle `33d97b13bc37c7a38b56fc8e379222f943145caa58f90126da0982c22cf38878` matched the Stage-J manifest.

Each linked run contains `result.json`, `host.log`, `before.png`, `lost-1.png`, `lost-2.png`, `restored-1.png`, `restored-2.png`, `helm.png` and the three HUD-free `*-gl.png` captures. `python -B Tests/RenderRecovery/proof.py` rechecked both stock failure signatures, both listener passes and the screenshot regions offline. The archive contains raw recordings, not a replacement game build.
