# Solar Cutthroats · Ship workshop

This is the four-ship art source set, **not** an installation, executable or complete Unity project. Extract `Workshop.zip` into a new directory; never merge it over a working project. The kit includes the upstream hulls, their original Blender scenes, 16 transparent studio PNGs, fitted ornament inputs, packed resource witnesses, finish maps, source lighting, builder, viewer template, precise dependency lock, subsets of the Flight renderer and verification code. `Art/FittedFleet/README.md` explains how to use the result. No installed packages, editor, font binaries, credentials, browser profiles or saves are in the ZIP.

For instant use open the separately supplied `Fleet.html`. To edit without rebuilding anything, unzip `Studios.zip` separately and see `Studio-guide.md`. Don't confuse `Art/Shipyard/Source` (the underlying studio) with `Art/FittedFleet/Studio` (finished, fitted, keyed scenes).

## Reproduce from the extracted root

Windows reference: Python 3.14.9 with NumPy 2.5.5 and Pillow 13, Blender 5.2.2 LTS, Node 20.11.0 and the exact `Playtest/package-lock.json` versions. Do not disable Python assertions. Use the locked dependencies in `Playtest/node_modules`; if starting on a new machine, run `npm ci --prefix Playtest` once on a trusted connection. It needs no game service. Rebuilds here used a local package cache, not a fresh registry install. Run from this kit's root, in Git Bash:

```sh
python -B Tools/FittedFleet/build.py
python -B Tools/FittedFleet/light.py
python -B Tests/FittedFleet/check.py
node Tests/FittedFleet/replay.mjs
python -B Tools/FittedFleet/page.py
python -B Tools/FittedFleet/plates.py
python -B Tests/FittedFleet/plates.py
node Tests/FittedFleet/page.mjs
node Tests/FittedFleet/page.mjs --static
```

`build.py`, `light.py`, `page.py` and `plates.py` take `--check` for **read-only** byte comparisons after building. The first two require only Python, NumPy, Pillow and the included art inputs. `page.py` uses local esbuild and WOFF2 via the lock. `plates.py` also uses Garamond and Consolas from `C:/Windows/Fonts` for the labels. Font files are not included in the print tool. Expect differences on other codec/font versions. Page tests use an installed Chrome or `GAME_BROWSER` path; `--quick --software` is a shorter SwiftShader smoke test including recovery. The four supplied `*_beauty.png` renders also serve as the input for the static WebGL fallback. No outside requests are made by the finished HTML; third-party notices are in Guide.

### Editable near ships

```sh
B='C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
"$B" -b --factory-startup --disable-autoexec --offline-mode --python-exit-code 1 -t 8 --python Tools/FittedFleet/studio.py -- --assemble
"$B" -b --factory-startup --disable-autoexec --offline-mode --python-exit-code 1 -t 8 --python Tests/FittedFleet/cold.py
```

`--assemble` regenerates the four **derived** scenes at `Art/FittedFleet/Studio`. It opens the original scenes with scripts disabled, preserves their studio and standard views, and replaces the meshes **in memory only** before saving to a different location. The reference originals under `Art/Shipyard/Source` are never saved. Blender writes nondeterministic scene metadata; test saved content, topology, embedded image bytes and playback, not byte identity of regenerated `.blend` files. Copy any edited scenes elsewhere before assembling. For a draft without touching the included PNGs add e.g. `-- --ships 24 --draft --render beauty casting transom split` after the studio script path instead of `-- --assemble`. To regenerate all 16 PNGs replace it with `-- --render beauty casting dial scroll crown transom split`. This last command **replaces** the supplied PNGs. Then rebuild plates and HTML. Use the unmodified PNGs for reproducibility.

### What the tools check

- `build.py` rejects drift against `Art/ShipLOD/metrics.json` and the approved sources. It keeps the original binary geometry and sail art, matches the actual four mounted HCR1 files against the crest compiler and attaches five finish groups per decorated end. It does not modify the GLBs it reads. `surfaces.py` repacks the surface library: base colour sRGB, exported V reversal handled in the normal map, red AO, green roughness from 1 − smoothness and blue metalness. Constant-metal parts keep their actual scalar response. The additional half-metre engraved tile and the inclusion of close trim on far ships are for this study. `light.py` filters the orbit HDR in linear light with studio cards, not an LDR screenshot.
- The **Breakup** clip uses metres and seconds, root translation and quaternion tracks at 10 Hz. `replay.mjs` compares to the supplied Flight `Vessel.frame` in ship-local space at 30 Hz and on out-of-order seeks. `cold.py` opens all four saved Blender files, verifies the packed textures, environment and section assignments and checks animation in Blender's Z-up coordinates. Contact registration is the game's job, not a mesh collider in this package.
- `page.mjs` parses each source GLB, compares visible triangles and actual colour draws by section, opens the bundled HTML offline, checks the eight GLB downloads byte-for-byte, verifies PNG exports, rendering after context recovery and compact layouts. Reports go to a fresh `Evidence/FittedFleet/offline-*` directory. Static mode must still export models. `--base` on this test or `check.py` is an intentional negative control for a **full project** containing the earlier drydock or original hulls, not the acceptance command.
- `archive.py` creates `Workshop.zip` (inputs) and `Studios.zip` (finished scenes) only at unused paths. `--workshop-only` and `--studios-only` select one. In the original project `python -B Tests/FittedFleet/clean.py --rebuild --blender "$B"` compares both archives to their allowlists, extracts both privately, copies only the locked installed modules, uses the supplied PNGs, regenerates all eight GLBs, rig, HTML, three sheets and their index, reopens the delivered and regenerated scenes, and re-packs the Workshop ZIP exactly. This is a **publication test against the source revision it was packed from**; later changes in live Flight sources should be diagnosed as revision differences. In the extracted workshop the duplicate `START-HERE.md` is this same document. No binaries from Unity or the game run as part of these checks.
