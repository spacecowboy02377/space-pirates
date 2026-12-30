# Space Pirates / Observatory

[Open the proof sheet](Proof.png) · [Source URLs, native dimensions, checksums and per-file credits](inputs.json) · [QA measurements and output hashes](verified.json)

The runtime directory is `../../Unity/Assets/Resources/Surface/`. It contains only the four globe PNGs, one lighting panorama and six three-map material sets. The proof image is a Python look test, **not** an engine screenshot. Its atmosphere, cloud shadow, sun glow, globe scales, sample tints and strip lights are illustrative and are not baked into the material colours. Each strip-lit material sample is shown at one source pixel per pixel with the U and V boundaries passing through its centre.

## Rebuild or verify

Run from `Art/Observatory` with Python 3.11 or later, Pillow and NumPy. The recorded build used Python 3.14.9, Pillow 13.0.0 and NumPy 2.5.5; use these versions on the same platform for byte-level comparisons. No Unity process, API key or paid service is involved.

```text
python -B build.py                # all maps, sheet, QA, verified.json
python -B build.py --proof-only   # existing maps -> sheet and fresh report
python -B build.py --check        # read-only QA and match against recorded hashes
```

`planets.py`, `orbit.py`, `materials.py` and `proof.py` also run separately. A complete local `sources/` permits offline rebuilds. This large cache is ignored by this folder's `.gitignore`; copy it separately for an offline handoff. If a source is absent, a full build retrieves its exact bytes from `inputs.json` over HTTPS. The generator refuses changed checksums, does not replace user-edited sources, and publishes each completed texture only when its content changed. The lighting and material seeds are fixed. The proof uses system Segoe UI on Windows and Pillow's default font elsewhere; font differences can change only the proof. No fonts are distributed.

## Coordinate and colour conventions

- **Earth.png, Night.png, Clouds.png, Moon.png** — 4096 × 2048 equirectangular, north at the top of the file, longitude −180° to +180° from left to right. Longitude zero is centred. Repeat U and clamp V; use the same longitude offset for the three Earth maps. At a bottom-origin texture coordinate, `u = 0.5 + longitude / 360`, `v = 0.5 + latitude / 180` (degrees). Colour channels are sRGB. The Earth and Moon have no baked day/night terminator.
- **Night.png** — black-background, warm RGB city emission. Gate it on the night side. **Clouds.png** — straight, linear coverage in alpha, 0–255. RGB is intentionally almost white even where alpha is zero. Do not infer cloud coverage from luminance or multiply alpha twice.
- **Sky.hdr** — 4096 × 2048 Radiance RGBE, `-Y 2048 +X 4096`, scene-linear and equirectangular. Original synthetic sky, not a star catalogue. Unit-sphere noise, a quiet inclined dust band, temperature-varied points, a restrained corona and an antialiased 0.533° solar disk with limb darkening. Energy is scene-relative, not calibrated in lux or nits. The peak channel is 54,528; disk-integrated luminance is approximately 3.103 in linear scene units × sr. Nearly all directional energy resides in the small disk. Preserve the HDR range. If using a separate directional light, match the sun and account for the disk's contribution rather than doubling it.
- **Sun orientation** — 58.5° right of panorama centre, 18.5° above the equator. File coordinates `(u, row/H) = (0.6625, 0.397222…)`; bottom-origin `(u, v) = (0.6625, 0.602778…)`. This is a texture direction, not a prescribed Unity world-axis convention.
- **Material textures** — 1024 × 1024, repeat U and V. `key.png` is an sRGB, neutral RGB tint carrier. `key_N.png` is an RGB tangent normal: +X right, +Y up, +Z outward, decoded linearly. `key_M.png` is linear **R metallic / G ambient occlusion / B detail mask / A smoothness**. Alpha is data, not transparency. Metallic is exactly 255 for metal and gold and zero elsewhere. Apply transparency/refraction to glass in the material, not in its mask. Each map set shares one periodic height and wear model.

| Key | Relief and finish | Mean grey / 255 | Mean smoothness |
|---|---|---:|---:|
| `metal` | Linear machining tracks, pits, broken scuffs | 195 | 0.635 |
| `gold` | Rounded planishing marks, light curved polishing scuffs | 212 | 0.806 |
| `wood` | Bent growth rings, knots, longitudinal pores | 186 | 0.408 |
| `cloth` | Two-over-two twill, spun yarn and loose fibres | 193 | 0.233 |
| `glass` | Broad flow waves with very fine handling marks | 224 | 0.931 |
| `rock` | Irregular slabs, mineral lenses, secondary cracks and chips | 176 | 0.299 |

## Provenance / credit lines

The six upstream rasters are kept unmodified. The finished textures are adaptations, **not** representations of simultaneous observations or current weather. The orbital panorama and the eighteen material images are original procedural outputs, with no external art inputs.

- **Earth.png** — Blue Marble: Next Generation, August 2004, by Reto Stöckli, NASA Earth Observatory / NASA Goddard Space Flight Center. Inputs: 21600 × 10800 surface with topography, and 5400 × 2700 topography with bathymetry.[1][7][9] Reduced and graded the land, used the companion layer subtly for shelf and deep-water tones, corrected an Arctic fill artefact, and reconciled the wrap. No cloud layer was added.
- **Night.png** — NASA Earth Observatory, Black Marble 2016, 3 km grayscale, Suomi NPP VIIRS. Science: Miguel Román (NASA/GSFC); image processing: Joshua Stevens (SSAI).[2][6] Reduced using a power mean, suppressed open-ocean noise with the day coastline, retained a tight shoulder around bright centres and graded lights from amber to warm white.
- **Clouds.png** — NASA Goddard Space Flight Center, Blue Marble (2002), Reto Stöckli; enhancements by Robert Simmon. This is a historical visible/thermal composite.[3] The original Visible Earth 57747 8192 × 4096 TIFF was recovered using a mirror and independently matched byte-for-byte to the archived NASA file.[8][10] Converted grayscale to coverage, restored fine contrast, reconciled polar and dateline edges, and supplied straight white RGB.
- **Moon.png** — NASA Scientific Visualization Studio, CGI Moon Kit #4720; Ernie Wright (USRA), Noah Petro (NASA/GSFC); LRO/LROC WAC team (Arizona State University) and LOLA instrument team. Inputs: 2025 sRGB colour map centred at 0° and the 16 samples/degree unsigned LOLA elevation grid.[4] Pillow decodes the colour TIFF to RGB8; the elevation grid is processed in float from its 16-bit samples. The grade incorporates weak, non-directional local curvature for readable crater rims, not a baked light direction.

**Use note.** Credit the imagery sources in the game's credits. NASA's media guidance covers texture maps, asks for acknowledgement and prohibits implying endorsement. Third-party rights and NASA branding are not granted by that guidance.[5] No logos, insignia, people or character art are included. This library does not assert a blanket CC0 licence over NASA material. Suggested compact credit:

> Earth imagery adapted from NASA Earth Observatory / NASA GSFC, Blue Marble (Reto Stöckli, Robert Simmon) and Black Marble (Joshua Stevens, Miguel Román; Suomi NPP VIIRS). Moon adapted from NASA Scientific Visualization Studio's CGI Moon Kit, Ernie Wright and Noah Petro, using LRO/LROC (ASU) and LOLA data. No NASA endorsement implied.

## What was checked

`checks.py` reopens the exported files. Tests cover dimensions and channel types; land, ice, ocean and six city landmarks; Moon orientation via Mare Crisium and Tycho; cloud coverage distribution and correlation with the source; dateline and polar consistency; normal lengths, mixed derivative cancellation and tangent-axis signs; grayscale equality and exact metallic bytes; AO/detail/gloss spread; cross-material correlation and wrap gradients in both axes. The wrap metric compares the last-to-first step with ordinary neighbouring steps, since periodic textures have distinct edge texels rather than duplicate gutters.

The independent RGBE decoder validates packet lengths and orientation, measures the solar centroid, peak, latitude-weighted disk energy, dark-sky distribution and highlight population. The delivered HDR was also decoded with FFmpeg to planar float RGB and compared channel-for-channel to the independent reader. See `verified.json` for the generated measurements and SHA-256 of each delivered file. No Unity import, scene or rendering settings are changed by this package.

## Sources

[1] https://science.nasa.gov/earth/earth-observatory/blue-marble-next-generation/base-topography — NASA Earth Observatory: Blue Marble Next Generation with Topography
[2] https://science.nasa.gov/earth/earth-observatory/earth-at-night/maps — NASA Earth Observatory: Earth at Night / Black Marble flat maps
[3] https://science.nasa.gov/earth/earth-observatory/the-blue-marble-true-color-global-imagery-at-1km-resolution — NASA Earth Observatory: The Blue Marble (2002)
[4] https://science.nasa.gov/svs/cgi-moon-kit — NASA Scientific Visualization Studio: CGI Moon Kit
[5] https://www.nasa.gov/nasa-brand-center/images-and-media — NASA Images and Media Usage Guidelines
[6] https://science.nasa.gov/svs/black-marble-2016 — NASA Scientific Visualization Studio: Black Marble 2016 credits
[7] https://science.nasa.gov/earth/earth-observatory/blue-marble-next-generation — NASA Earth Observatory: Blue Marble Next Generation
[8] https://web.archive.org/web/20160304234613id_/http://eoimages.gsfc.nasa.gov/images/imagerecords/57000/57747/cloud_combined_8192.tif — NASA GSFC / Visible Earth 57747: original 8192 px TIFF, archived copy
[9] https://science.nasa.gov/earth/earth-observatory/blue-marble-next-generation/base-topography-bathymetry — NASA Earth Observatory: Blue Marble with Topography and Bathymetry
[10] https://raw.githubusercontent.com/voltura/voltura-worlds/main/assets/orbit/earth-clouds-8192.tif — Exact TIFF mirror (voltura-worlds); original NASA checksum matched
