# 72 · Finish allocation in Flight

**Keep the 13 distant paint maps.** The duplicate uploads were in `Shipyard.finish`, not the LOD GLBs. The production change is the scope of `Tests/LodBudget/finish.patch` only. The generated pairs do not write to an app build, save, server or asset directory.

## What changed

Three r174 caches WebGL textures by Source **and** upload settings, including `flipY`; texture transform matrices are not in that key. The old procedural texture and glTF clone shared an image but uploaded it in opposite orientations. Now both views use `flipY=false`. The glTF view stays identity. The repeat-wrapped boxes and pipes use `-V` (equivalent to `1-V` modulo a repeat) and negative `normalScale.y` to cancel the flipped derivative bitangent. This is valid for these fittings: no explicit tangent attribute and no clamp on V. The test checks those assumptions and the sampled coordinates across seams. Both static matrices are computed once. Only loader-provided finishes are touched; authored maps, normal scales and animated texture transforms are not frozen.

## Why keep the separate paint?

- The matched Stage-I audit in `Evidence/LodBudget/summary.json` attributes **2,331,072** additional array bytes to the four far geometry sets, not to the 13 images. The GLBs contain **433,163** compressed PNG bytes. Decoded RGBA8 costs **3,671,040** base bytes and **4,894,588** bytes including the mip levels also observed on Stage-M artwork. These are distinct accounting measures, not additive readings from a memory profiler.
- Four 384 × 512 trim atlases use **4,194,288** mip-inclusive bytes and have no same-name hero image. They bake the gallery, windows, trim, deck and palette chips into the reduced meshes' different UV layout (`Tools/ShipLOD/atlas.py`). The remaining **700,300** bytes buy nine reduced canvas and flag images. Three flags have no matching hero mip dimensions. For the other six, the test attaches the actual hero mip 3 and corresponding far base to a read-only diagnostic framebuffer: all six differ in RGB. The packed view witnesses depth-passing draws for every one of the 13 maps, not merely a successful load. No asset substitutions are needed to test this.
- In the archived matched Lean packed field, main-camera hull calls fell **624 → 354** and the median whole-frame triangle count fell **1,967,648 → 809,574** with LOD. The CPU cost included 12 more opaque material refreshes and 53 extra texture slots. Those tradeoffs describe the complete LOD tier, not an isolated speedup from a texture. The new work removes a separate cost common to both configurations. No frame time, process RAM, hardware VRAM or GPU timing claim follows from the software run.

## Reproduce from the project root

```sh
node --no-warnings --test Tests/FinishFix/finish.test.mjs Tests/LodBudget/finish.test.mjs
node Tests/FinishFix/run.mjs
node Tests/FinishFix/verify.mjs pair-XXXXXX
python -B Tests/FinishFix/proof.py pair-XXXXXX
```

Use the **new** pair directory basename printed by the runner for the last two commands. The CPU suite uses the installed Three implementation and Stage-I PNG/GLB reference loader. `run.mjs` uses one local Chromium session, serial fresh contexts, offline fulfillment at `https://fleet.invalid`, no audio startup, no real socket and explicit ANGLE SwiftShader. `GAME_BROWSER` can override the local Chrome path. Only the private `Views.cs` test driver is compiled with the installed .NET 8 compiler, against a temporary copy of the archived Stage-M assembly. It never runs the host entry point. No restore or installs. The driver generates real `GameSession`, `Instruments.Press` and `Codec` packets; test damage comes from `World.Hit`. The two first-repair packets come directly from the hashed FleetPerf battle tape. Test output and temporary working files stay under `Evidence/FinishFix`.

Both in-memory bundles use one snapshot of Flight source, with only `assets.js` changed. Before is the byte-identical original loader saved in `Playtest/QA-LOD-Fleet`; after is current `Playtest/src/assets.js`. The script checks served resources against Stage-M's manifest. The QA hooks replace transport and rAF registration, expose Ocean, skip audio startup and replay a deterministic frame clock/particle seed. The browser presses the actual cabin, deck, Chart, Repairs, repair, lookout, flare and helm keys; their outgoing orders are checked. This is source-render verification, not uninstrumented distribution QA. `--red` is only for the original source before applying the fix; it intentionally fails when the first repair raises the WebGL texture count.

Three's opaque sort uses material IDs. Uncontrolled bitmap completion moved a couple of far edge samples in an exploratory run, so the pair releases the 22 real `createImageBitmap` results in order of unique PNG byte size. No pixels, materials or draw calls are substituted. The probe queries `TEXTURE_IMMUTABLE_LEVELS` instead of rounding up Three's fractional JavaScript level argument on 192-pixel images.

Each `result.json` records the GPU backend, hashes, texture handles, storage levels and formats, uploads, mip generation, camera and visibility state, GL sample queries, ordered input, and frame PNG hashes. Paired assertions require matching geometry, draw counts, quality, camera, cuts, plumes, controls and depth witnesses. Outside procedural views the captures must be pixel-exact. In procedural views the maximum tolerance is one 8-bit step on at most 100 of 518,400 pixels. PNG comparisons include alpha. `comparison.json` holds the actual per-frame differences and allocation totals. `fittings.png`, `fleet.png` and `skins.png` are reduced presentation sheets. `details.png` uses 2× nearest-neighbour crops. None are comparison inputs. The full-size `before/` and `after/` PNGs remain the authority.
