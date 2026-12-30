# Solar Cutthroats · Drydock

Open **`Art/Drydock/Drydock.html`** in current Chrome or Edge with WebGL 2 enabled. You can move that file on its own. No server, game, installation, network, microphone, music or login. This is an inspection tool, not a damage simulation.

- **1–4** select Keelwing, Silk Knife, Shearwater and Secondhand Ghost. Drag to orbit, wheel to zoom, right-drag to pan. Arrow keys orbit, +/− zoom. **F** fits the current selection, **R** resets the whole ship to its quarter view. **T** starts or pauses the turntable. Manual input stops it.
- **Compare art (C)** places the selected locked study next to the live view. Quarter uses the original concept. Profile, Bow, Stern and Overhead use the matching approved turnarounds. Click the image to enlarge it. Orbit independently to inspect differences; click a preset to realign. The images are design studies, not exact camera registrations. The ruler is measured at the orbit target, not the near surface.
- **Near / Far (L)** swaps real GLBs without moving the camera. **W** toggles a depth-tested, lit wireframe; zoom or switch to Far to read dense topology. Click a damage root or double-click geometry to centre and isolate it. Escape restores all geometry. Counts are source triangles, not GPU timing estimates. Fore sail and Aft sail correspond to `ForeSail` and `AftSail`; hardware follows the authors’ groups, not cutting planes.
- **Download GLB** saves the original selected detail level. **Sources** offers the editable near `.blend`, current study, model and full source ZIP. **Save current view** exports a transparent PNG at the displayed canvas resolution, including the chosen angle, root and wireframe setting. Isolation and wireframe do not edit the download. The source ZIP beside the HTML and the one embedded in it are identical.

## Rebuild offline (optional)

The ZIP is source, not an installer. Extract it and run `python -B Tools/Drydock/build.py --packed` from the extracted root with Python 3.11+ (standard library). This regenerates the page and ZIP under `Art/Drydock` using the supplied local Three.js bundle. `python -B Tests/Drydock/check.py` verifies the archive and tests a separate offline rebuild. For edits to the HTML structure, styles or interactions use `Tools/Drydock/layout.html`, `style.css` and `inspector.js`.

In the original full workspace, `python -B Tools/Drydock/build.py` refreshes the vendor bundle using only Playtest’s existing Three.js and esbuild. `node Tests/Drydock/proof.mjs` uses the existing Playtest Playwright driver and installed Chrome (`GAME_BROWSER` may override the executable path). The test opens the delivered file in a muted, offline 1000×640 context and writes screenshots and `loads.json` to `Evidence/Drydock`. It never starts a player. Browser QA dependencies are not shipped in the ZIP.

## Provenance

Shipyard: four original `Art/Shipyard/Web` GLBs and packed `Art/Shipyard/Source` Blender scenes. ShipLOD: matching far exports in `Art/ShipLOD/Web`. Their checksums are verified against `Art/ShipLOD/metrics.json`. The 20 displayed JPEG studies are verified against `Art/Locked/approved.json`: Broadside-v2 for 02/05/10 and Ghost-v3 for 24. Manifests retain original metadata, including entries for unrelated plates and engine formats not shipped here. No assets are regenerated or altered. Geometry uses metres, +Y up, +Z bow; Ghost’s broadside study faces the other way.

Three.js includes OrbitControls, GLTFLoader and RoomEnvironment. Its MIT licence and esbuild’s build-tool notice are included under **Credits** and in `Tools/Drydock/vendor/credits.txt` inside the ZIP. The licences apply to their respective libraries, not the art.
