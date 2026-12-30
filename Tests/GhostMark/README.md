# 24 Secondhand Ghost · The Last Fix · 04.5 candidate

`GhostMark.patch` is the only production change, against `Art/Shipyard/paint.py` from 04.4. Nothing was applied to the shared tree. No source art, fonts, extra maps or runtime code are needed by the generator.

Open **[Helm](../../Evidence/GhostMark/Helm.png)** and **[Cloth](../../Evidence/GhostMark/Cloth.png)** at 100%. Left = staged 04.4, right = candidate. [Originals](../../Evidence/GhostMark/Originals/) contains `Last-Fix.png` (straight RGBA ivory plate, 896×960 at 320,24 before glow and flecks), `24_great.png` (1536×1024) and `24_great-lod.png` (192×128). The editable paths, cut marks and wear live in `_last_fix` in the patch.

The locked Ghost-v3 skull is deliberately stepped. This keeps its position, pale jawless mass, dark sockets and violet digital fringe, **not** its square edges. The broken astrolabe, split pole star, chipped temple, cheek hatching and uneven teeth are new. The teeth foreshorten at the high helm angle, and the fine cuts merge at fleet distance. No changes to the eight locked files. The old stencil is only a palette proof and source of the 40 detached flecks. The original RNG seeds, cloth ramp and all 256 indexed colours remain intact.

## Private replay · Git Bash from `D:/space pirates`

Use the 04.4 source and the local Flight and Unity ZIPs in `Evidence/Packages/Release044`. Tested with Python 3.14.9, NumPy 2.5.5, Pillow 13.0.0, Git, Node 20.11.0, existing `Playtest/node_modules` and installed Chrome with WebGL2 HDR and GPU timer queries. No server, user account, downloads, Unity launch or player data.

```bash
git -c core.autocrlf=false apply --no-index --check Tests/GhostMark/GhostMark.patch
python -B Tests/GhostMark/replay.py && node Tests/GhostMark/run.mjs && python -B Tests/GhostMark/report.py
```

`replay.py` applies the patch to a copy under `Evidence/GhostMark/work`, rebuilds just 24, runs PaintTest and checks binary equivalence outside the great map. `run.mjs` intercepts local assets in disposable offline Chrome contexts. It uses the unmodified Flight Ocean, sail, damage and Optics render path at High, 1920×1080, with a held browser-only world packet, not a live voyage. `report.py` can independently verify saved frames and remake both sheets without `work`. Do not substitute a changed mesh/fitout for the stock inputs: equivalence checks intentionally fail on unrelated edits.

## Measured effects

- `Evidence/GhostMark/assets.json`: 511,869 RGB texels changed (32.54%, including removal of old halo), bounded by (327,51)–(1214,980) inclusive. Bright area (all channels >225) 20.50% → 14.21%. Distinct 4-pixel crown edge columns left/right 7/6 → 29/39. All 11 other generator cases match, including all eight other shipped paints. Warm offline `fabric(24,'great')` median 297 → 459 ms in eight alternating pairs; no generation at runtime.
- Near/far PNG +74,113/+8,077 bytes, GLB +74,112/+8,080, SCF2 +74,113/+8,077. Same GLB structure except image length, alignment and offsets; all 308 other buffer views identical. Both SCF2 files match after replacing only that length-prefixed PNG. Same mesh, UVs, alpha cuts, material, sampler and base texture memory. Same 45/16 batches and 167,202/11,880 triangles. Across 27 near/far CPU projections coverage was unchanged (minimum IoU 0.95365, worst cloth MAE 4.294/255).
- `WebGL/render.json` and `summary.json` under `Evidence/GhostMark`: all 39 stock assets checked against Flight ZIP. Only the two 24 GLBs differed. Seven A/B poses matched exactly in transform, geometry, material, depth hash and draw budget, including a live shader puncture. Labels are camera zoom settings (72/32 m = 75.24/33.60 m to root); remote is 359.89 m to root. No changes above 1 RGB code outside the projected paint area plus a 20 px postprocess margin. Unaltered repeats also varied by up to 1 code.
- Chrome 159.0.8154.113, RTX 3080 D3D11. Helm 133 calls / 488,554 triangles, close 130 / 365,962 both ways. Per pose: 48 alternating A/B pairs plus 24 A/A controls, eight full postprocessed draws per timed batch, no readback in timings. Median GPU ms/draw helm 0.448 → 0.420, close 0.568 → 0.538; paired median changes −0.014/−0.002 ms vs control absolute p95 0.150/0.098 ms. No clear regression or gain. This is not live FPS or native Unity timing.

## Integration owner only · separate release checkout

Apply with the same `git apply` command **without** `--check`. Rebuild `python -B Art/Shipyard/build.py 24` then `python -B Tools/ShipLOD/build.py 24`. Refresh `python -B Tests/ShipLOD/proof.py` **before** `python -B Tools/ShipLOD/Stage.py` and its `--check` (staging requires current hashes). Refresh 24 byte counts in the Shipyard catalogue if published. Re-engrave 24 with `python -B -c 'from Art.HullPortraits import engrave as e;e.PLATES={"24":e.PLATES["24"]};e.main()'` and mirror `Art/HullPortraits/24-broadside.png` to `Unity/Assets/Resources/HullPortraits/24.png` for FleetProof. Isolated broadside/oblique PNGs grew 748/1,350 bytes, with identical alpha; whole-plate palette fitting can shift thumbnail RGB beyond the sail. Rebuild derivatives from the final integrated hull, not from this test tree.
