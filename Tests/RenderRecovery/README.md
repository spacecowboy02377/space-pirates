# Flight / mid-voyage WebGL recovery

From `D:/space pirates`, run one at a time. An existing stage (Stage-J for the historical comparison), installed Chrome (`GAME_BROWSER` may override), Playtest's `playwright-core`, Node and .NET are required. Each label creates a **new** directory under `Evidence/RenderRecovery`; never reuse a label. No build, game checkout edit, real player profile or installation is needed.

```sh
# Integrated builds: pass the suffix of a complete Evidence/Builds/Stage-* directory.
node Tests/RenderRecovery/run.mjs clean-current --stage=O
node Tests/RenderRecovery/run.mjs clean-current-optics --stage=O --optics
# Historical before/after, using the original archived build:
node Tests/RenderRecovery/run.mjs fresh-stock
node Tests/RenderRecovery/run.mjs fresh-listener --candidate
node Tests/RenderRecovery/run.mjs fresh-stock-optics --optics
node Tests/RenderRecovery/run.mjs fresh-listener-optics --candidate --optics
```

Exit 0 = all recovery checks passed; 1 = recorded regression (the supplied Stage-J fails on the environment probe); 2 = interrupted exercise. A missing prerequisite or occupied port is not a valid recording. Read `result.json`, not just the exit code. No changes are made to the stage. `--candidate` **only** serves the added restore listener from `probe-refresh.diff` in this one page's `flight.js` response, translating the canvas and `illuminate` names to Stage-J's bundled names. It is not a rebuilt game. For current builds use `--stage` without `--candidate`. Do not delete stale GL objects during restoration: the lost context has already reclaimed them. Stage-N called dispose on its previous probe, raising INVALID_OPERATION; the Stage-O integrated builds must recover without any GL errors.

## Exercise

- Refuse an existing listener, start only the selected stage DLL on `127.0.0.1:39463` with its own disposable `--saves`, and wait for its own startup line. Use fresh muted headless Chromium, SwiftShader, no permissions and local requests only. Close only that browser and spawned host; verify port release and remove the private scratch tree.
- Launch High, Solo / Free sail / 02 Keelwing. Select ore (`N`), fly to it (`Enter`) and orbit the camera by a fixed right drag. The stable view puts the actual ship and deposit in frame. Fail if pre-loss drawing, WebGL status or the initial lighting probe is invalid. The server runs normally; live sky, wind and tick numbers can differ.
- On `#sky` only, request `WEBGL_lose_context.loseContext()`, observe the **browser's** trusted event and the game's own `preventDefault`, verify loss and advancing host frames, then request `restoreContext()`. No dispatched synthetic event, test-side `preventDefault`, reload, quality change, resize, new voyage or UI fallback. Do this twice on the same page. After each restoration use H and click Close. Finally hold/release W and brake with C; check real websocket controls, host throttle and visible sail percentage.
- `probe.mjs` observes WebGL bindings on the page, not game objects. It recognises perforated sail (`puncture[0]`), metal hull (`metal.png` + normal), procedural stone (`map === bumpMap`, 256²), crystal (`map === emissiveMap`, 192×128) and post shaders via their active uniforms. The lode is **not** proved by a successful request for `rock.png`. One representative draw per group is sampled each frame. Local texture IDs are assigned on WebGL allocation. Inspect two consecutive rendered frames before and after each loss. Hash 64² centre patches of actual bound textures (or the whole 1×1 fallback), using RGBA bytes or float readback as appropriate. For the reduced glow texture read the full image. Bind a temporary FBO to **both** binding points during synchronous reads, then restore the previous bindings; a read-only binding alone can confuse the default multisample resolve on ANGLE. No writes to the sampled textures. Check GL errors before and after readback.
- Verify that the HDR scene target and depth attachment feed the temporal pass, frame one's output is frame two's history (ID and sample hash), the nonempty glow and temporal output feed the final on-screen draw, and the canvas contains real colour. `*-gl.png` is captured inside rAF before the default framebuffer is discarded; other PNGs include the DOM HUD and 2D overlays. These are live frames, not aligned pixel-difference test inputs.
- Normal runs leave the clock untouched. On slow software frames Flight intentionally disables active history blending and shutter. The **separate** `--optics` control sets only the two sampled rAF deltas per observation to 1/60 s; it does not accelerate frames, the host, timers or network. Require both frames to use active hold and shutter, and at least one moving-geometry draw into the sampled velocity texture with nonzero vectors per pair. A stationary repeated tick may legitimately clear motion to zero (`Motion.collect`). No frame-rate or hardware claim.

## Replay the evidence without Chrome

```sh
node Tests/RenderRecovery/check.mjs Evidence/RenderRecovery/stock/result.json
node Tests/RenderRecovery/check.mjs Evidence/RenderRecovery/listener/result.json
python -B Tests/RenderRecovery/proof.py
```

`check.mjs` applies the same recovery gates to one saved run. `proof.py` (existing Pillow) cross-checks the four archived runs `stock`, `listener`, `stock-optics`, `listener-optics`, checks the specific stock failure rather than accepting any red result, verifies nonblank vs lost image regions and rebuilds `Evidence/RenderRecovery/proof.png`. See `Evidence/RenderRecovery/report.md` for findings. The regression is in image-based lighting, not in the orbit panorama itself.
