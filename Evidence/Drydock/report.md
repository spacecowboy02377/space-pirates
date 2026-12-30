# Drydock · offline inspection proof

**Pass.** Open `../../Art/Drydock/Drydock.html` directly. No launcher, server or installation. The ZIP in Sources matches `../../Art/Drydock/Drydock-source.zip` byte for byte and rebuilt the identical HTML in a fresh directory with only Python’s standard library.

Muted Chrome, network offline, 1000 × 640 and compact 900 × 600. The only non-blob request was the HTML file. No page or console errors. No player, Unity, microphone or benchmark.

| Design | Near / far triangles | Browser render | Live comparison |
|---|---:|---|---|
| 02 Keelwing | 145,854 / 10,596 | [PNG](02-render.png) | [Profile](02-compare-profile.png) |
| 05 Silk Knife | 130,980 / 10,416 | [PNG](05-render.png) | [Profile](05-compare-profile.png) |
| 10 Shearwater | 157,740 / 10,628 | [PNG](10-render.png) | [Profile](10-compare-profile.png) |
| 24 Secondhand Ghost | 167,202 / 11,880 | [PNG](24-render.png) | [Stern](24-compare-stern.png) |

- All eight GLBs decoded with their paint maps. The seven roots per GLB matched independently counted triangles for **56 isolations**. [Drive](24-Drive.png) · [Drive wireframe](24-Drive-wire.png) · [Fore sail](02-ForeSail.png).
- All 20 approved art views decoded. Orbit, pan, zoom, playback, picking, rapid ship changes and preserving the camera during detail switches passed. [Compact layout](compact.png).
- [Sources](sources.png): 17 download hashes matched the originals (8 GLBs, 4 Blender scenes, 4 study samples and the full ZIP). Four distinct transparent render exports had visible geometry and no clipped border pixels.
- Visual review: inspector layout, no generic landing-page patterns (0/10 diagnostic flags). Fixed the original solid-looking wireframe with a depth prepass and lit edges; no unresolved issues in the checked views.

[Browser checks, camera poses and image hashes](loads.json) · [Asset and archive hashes](archive.json) · [Controls and reproduction](../../Tools/Drydock/README.md)
