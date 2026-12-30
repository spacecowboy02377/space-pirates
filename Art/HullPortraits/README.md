# Hull register · launch miniatures

Use the **same PNGs** in Flight and Unity. All are 392 × 284 sRGB RGBA8, straight alpha, no labels or matte. `02`, `05`, `10`, `24` match Keelwing, Silk Knife, Shearwater and Secondhand Ghost. Use `NN-broadside.png` for the four comparable selection buttons and `NN-oblique.png` for a selected or larger inset. Leave the separate full-screen hero JPGs in place.

- **Flight:** replace only the `#ships` thumbnail source, not `#portrait`. Preserve the existing responsive widths. On the thumbnails use `object-fit: contain; mask-image: none; height: calc(100% - 2px); align-self: flex-start;` for every state. The old JPEG crop and right fade cut the rigging and galleries. At 800 × 520 the selected bar can also overlap the Ghost's keel without that 2 px allowance.
- **Unity:** `CanvasHud.Title` has a 98 × 71 thumbnail slot, exactly one quarter of this canvas. Use `ScaleMode.ScaleToFit` with alpha blending, no tint. Import as a regular sRGB texture with transparency, no NPOT resizing or lossy compression. Keep the selection number outside the art. Both sets suit the existing deep navy card field.

## Reproduce from the project root

Python 3.11+, NumPy and Pillow; no editor, renderer installation or network access. These commands only write under the three `HullPortraits` folders:

```sh
python -B Art/HullPortraits/engrave.py
python -B Tests/HullPortraits/check.py
python -B Tests/HullPortraits/parity.py
python -B Tests/HullPortraits/sheet.py
```

`engrave.py` reads each `Art/Shipyard/Web/NN.glb` with its matching `Art/Heraldry/NN/NN.glb` at original scale. The project CPU rasterizer resolves occlusion, GLB paint, normals and UVs at 3× per axis. Depth-sensitive line cuts, curved hatching, reflected edges and solar rims are confined to the mesh. The Ghost's stern ornament is edge-on in profile and naturally occluded from the bow. Coverage-banded colour reduction retains straight RGBA without a palette dependency at load time.

`check.py` checks budget, transparent margins, scale, legibility over dark panels, colour-independent separation and selection-bar clearance. `parity.py` compares the shipyard GLBs with SCF2, checks the crest exports, then independently projects runtime SCF2/HCR1 geometry at 2× per axis for the silhouette and sail tests. See `Evidence/HullPortraits/projection.json` and `contact.jpg`.

Optional: `python -B Tests/HullPortraits/preview.py` generates `Evidence/HullPortraits/selection.jpg` using the existing local 800 × 520 TideGlass and 1366 × 768 RejoinFlow Flight QA captures and a scaled reconstruction of the Unity thumbnail row. This is a layout composite, not a client run. Only the eight PNGs are runtime assets.
