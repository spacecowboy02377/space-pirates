# Solar Cutthroats · Fitted studios

Unzip to a new folder. **Open `Studio/02.blend` in Blender 5.2 LTS**, use the camera view (numpad 0 if needed), go to frame 0 and hit **F12**. Each file is independent; the material images and the lighting panorama are packed. These are actual meshes and keyed objects, not painted backgrounds. No Python add-on, external library or web connection is required to open the files. No automatic script execution is needed.

| File | Hull | `casting` camera | Second detail camera |
|---|---|---|---|
| 02 | Keelwing | Meridian Bird · bow | `dial` · suspended astrolabe |
| 05 | Silk Knife | Swallow & kris · bow | `scroll` · outer prow |
| 10 | Shearwater | Firewake · bow | `crown` · winged trident on stern |
| 24 | Secondhand Ghost | Borrowed Hour · stern | `transom` · the two flush, three-slit drives |

- **Animate:** scrub 0–330 at 30 fps. `beauty` is composed for frame 0; switch to `split` for frame 210. This is local motion of seven ship sections, without in-game drift, particles, accumulated sail holes or crew. Use a wider camera for the end of the motion. The clip is not a physics simulation.
- **Select:** expand the `Bow`, `Hull`, `Stern`, `Keel`, `Drive`, `ForeSail` and `AftSail` empties in the Outliner. Raised `Crest_…` meshes live with their actual section. Viewport overlays are off for presentation. Use the overlapping circles in the viewport header to show overlays. Edit a copy: moving a keyed root can be overwritten on the next frame. Change child geometry, or edit the root action deliberately.
- **Render:** `beauty`, `profile`, `bow`, `stern`, `deck`, `casting`, the named close-up and `split` cameras have custom **Output width** and **Output height** fields. Select a camera and use Ctrl+numpad 0 to make it active. Set the output resolution to those dimensions; Blender does not change the scene resolution when changing cameras. A camera name is not an animation cut. Cycles uses CPU, a transparent film, the shipyard lights and an orbit studio HDR. Use Rendered shading or F12 for the finish; Solid mode is not a material reference. Save the result with Image → Save As, RGBA PNG.
- **Keep the original:** these fully fitted near ships are art derivatives, not drop-in game resources. The player adds its own castings, rigs and damage. Changing a `.blend` changes neither hit boxes nor runtime meshes. Retain the separate original and its design lock, especially 24's integrated drive banks.

If you received `Studios.zip`, `SHA256SUMS.txt` covers these four scenes and this guide. In the full project the matching near/far GLBs, transparent renders, plates, offline `Fleet.html` and rebuild instructions are in `Art/FittedFleet` and `Tools/FittedFleet`.
