# Solar Cutthroats · The fitted fleet

**Double-click `Fleet.html` in an up-to-date local browser.** This single file works offline. It is a model inspector, not the game. Select a ship, drag to orbit, pinch or scroll to zoom and right-drag to pan. Use its two magnifiers for close-ups, the section list to isolate parts, and **Breakup** to scrub the seven-section animation. **Fit** leaves the close-up; **Reset** returns to an intact quarter view. **Save GLB** always downloads the complete selected tier including motion and raised fittings, even if isolated or hidden in the view. **PNG** saves just the visible ship on transparency. A static render and working GLB export remain available without WebGL 2.

- Keys: **1–4** ships, **L** near/far, **H** fittings, **W** wire, **T** turntable, **F** fit, arrows orbit, **+/−** zoom, **Space** play/pause, **0** reset, **?** guide. Escape returns focus to the view from a button or selector. Space activates a focused button; focused selectors and the scrubber keep their normal controls.
- For editable scenes see [Studio-guide.md](Studio-guide.md). `Studios.zip` is the small independent set of four packed Blender files and that guide. `Near` and `Far` contain the eight self-contained GLBs. `Plates` has three full-size sheets: `Fleet.jpg`, `Castings.jpg`, `Breakup.jpg`. `Renders` contains the 16 full transparent Cycles images, not captured gameplay. `Workshop.zip` is for regeneration and includes those images and the inputs, not the player or the finished `.blend` files.

| Design | Locked lineage | Near / far triangles including trim | Raised triangles per tier | Distinguishing details |
|---|---|---:|---:|---|
| 02 Keelwing | Broadside-v2 | 151,352 / 16,094 | 5,498 | Meridian Bird · Astrolabe |
| 05 Silk Knife | Broadside-v2 | 136,286 / 15,722 | 5,306 | Swallow & kris · Outer scroll |
| 10 Shearwater | Broadside-v2 | 163,032 / 15,920 | 5,292 | Firewake · Winged trident |
| 24 Secondhand Ghost | Ghost-v3 | 172,054 / 16,732 | 4,852 | Borrowed Hour · Slit drives |

The glTF files use metres, +Y up and +Z toward the bow. The gameplay C# coordinates reflect X relative to these files. The `Breakup` clip is an 11-second local study, not a full replay or the in-game respawn timer. It has a translation and a rotation track on each root. Runtime effects, momentum, crew and dynamic wind/tears are separate. Studio renders and the interactive viewer use different lights and tone mapping.

**Do not replace Flight or Unity resources with these GLBs.** The shared base triangles, sail silhouettes, rig and mounting transforms are preserved. These derivatives include the fitted ornaments in *both* tiers and add a fine engraved finish for inspection. The game assembles its own effects, distant mesh and close-only ornaments. The earlier `Art/Drydock` page remains useful for approved concepts versus unrigged base geometry. All release binaries, source archives, saves and art locks are separate.

Regeneration: read `Tools/FittedFleet/README.md` in the project or the Workshop extraction. Check results: `Evidence/FittedFleet/RESULTS.md` in the project.
