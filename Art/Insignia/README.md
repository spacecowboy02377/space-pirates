# Solar Cutthroats · The Last Tack

The lateen carries a split-brow death’s head. The turquoise jib follows the hook of a boarding sabre, and the blade doubles as a ship’s hull above the fractured Earth. The dark mount is a brass astrolabe with cyan bearing lights. All artwork is original vector geometry, without external images, fonts, scripts or linked assets.

## Handoff

- **Windows application:** `SolarCutthroats.ico` (astrolabe). `SolarCutthroats-transparent.ico` drops the mount. Both contain individually drawn optical cuts at **16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 80, 96, 128, 256 px**. The smaller entries are 32-bit BGRA DIBs with aligned AND masks; 256 is a lossless RGBA PNG.
- **Seal or large UI:** `emblem.svg` is the open master. `framed.svg` is a standalone assembled export, not an external reference. The equivalent `png/emblem-N.png` and `png/framed-N.png` files are straight-alpha RGBA in all icon sizes plus **512, 1024 and 2048 px**. Use the matching size rather than downsampling a large master to a tiny control.
- **Tiny UI:** `glyph.svg` and `png/glyph-{16,20,24,32}.png` omit the skull and dial to preserve the gold sail, luminous jib, sabre edge and horizon. Prefer the hinted PNGs at 16 or 20 px.
- **Proof:** open `../../Tests/Insignia/proof.png` at 100%. The middle rows come from the actual ICO resources, not resized previews.

## Source and offline build

Edit `glyph.svg` for 16–20 px, `src/taskbar.svg` for 24–40, `src/deck.svg` for 48–96 and `emblem.svg` for 128+. The two mounts are `src/rim.svg` and `src/astrolabe.svg`. Keep the source descriptions and the `<!--ART-->` mount slots. `src/hints.json` places single-pixel blade highlights, skull eyes and other accents at 16–40 px without changing coverage. Recheck these positions after moving any shapes.

From the project root, with the existing **Python 3.14.9, Pillow 13.0.0, resvg-py 0.5.0** environment:

```text
python -B Art/Insignia/build.py
python -B Tests/Insignia/proof.py
python -B Tests/Insignia/check.py
```

The export uses CPU supersampling and premultiplied filtering. No browser, GPU, installed fonts or network calls are used. The checks cover local SVG references, RGBA coverage, small-size colour separation, ICO directory entries, mask bits, decoded pixel equality and the 1:1 crops in the proof. These files do not modify a player or its build settings.
