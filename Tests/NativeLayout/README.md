# NativeLayout — offline HUD regression recorder

From `D:/space pirates` with Python 3.10+ and the already installed .NET 8 SDK:

```sh
python -B Tests/NativeLayout/check.py            # current source; 1 on layout failures
python -B Tests/NativeLayout/typefit.py          # optional: Pillow + Windows fonts; reads the completed trace
```

`--compare` and `verify.py` are historical A/B tools for the original Cycle and Course overlaps, not acceptance commands for the integrated HUD. Their exact-site, coverage and source-parity guards remain intact. Do not compare the historical `control.*` with a new `actual.*`.

## What runs

- `check.py` compiles the complete canonical `CanvasHud.cs` and `TacticalDisplay.cs`, Simulation, Session (except Direct) and the current `FrameCamera` / globe eye constraints with local Roslyn. SDK reference packs only; no restore, editor, player, saves, sockets or devices. The compile and temporary environment live under `Evidence/NativeLayout` and are removed. `Surface.cs` records the actual `Paint` path, GUI scale, ordered fills, labels, colours and hit boxes, including scroll transforms and clipping. Synthetic centre probes return commands to a recorder, never to live services or a player.
- `Scenarios.cs` creates in-memory `GameSession`s and calls real `Instruments.Press/View` and world commands. Four hulls, free/raid, all nine tabs including log, trading stalls, navigation, active and depleted deposits, boarding/defence/surrender, four leaks, deployment, drone, disabled, EVA depletion, medbay, both loss conditions and relaunch. Controlled poses, damage, booth coordinates and camera orbits exercise boundaries. The launch toast comes from `Flight.Show`.
- `Audit.cs` checks positive-area intersections (>0.01 units per axis), overpaint (fills with alpha ≥0.7 or later text rectangles), projections under tabs, readouts, radar and major backplates, trim, fixed actions and each actionable tray row at least once fully exposed. An intentionally clipped scroll row is not a failure if reachable. It repeats the same centre probes with F2 hidden and checks blank hidden repaints. `verify.py` streams both recordings and rejects differing source sets, missing scenarios, changed action geometry, dropped labels, displaced precision locks or false on-target trim cues.

## Evidence and limits

The full `Placards.cs` and `Manometer.cs` compile unchanged. The camera is built **after** sizing each viewport. `DeckMarkers` intentionally keeps same-layer crew and repair labels beside a tray, unlike `Tag` and `Marker`, which must disappear. Every deck fill (including stems and bracket edges) and caption must clear the actual tray and the rest of the HUD; focus must enclose the projected defender with the right public ID, HP and eight gold strokes. `PaintBeacon` and `PaintPin` draw in physical pixels. The cyan chevron must have all its strokes, clear labels and stem ink, and point to the local pirate’s projected hat or boots in company: each record includes `drawScale`, but all recorded rectangles share the original logical coordinates. `CalcSize` uses measured Consolas advances at the two pin sizes (7 px at 13, 8 px at 14). The local dial sink records activation and needle commands from the real occupied-ship/cabin fragment of `OrbitalStage.Draw`, not a duplicated gauge formula. The HUD card continues to read the home hull. Samples cover 28 and 28.01 kPa aboard another ship, layer changes, live and blocked watch trim, the last projectile slot, its refusal and reload.

`typefit.json` is a separate measurement of fully exposed labels, keyed to the gzip trace and the font files. It flags advances wider than the label when two nominal lines will not fit. It does not assert that Unity uses FreeType's exact line height, nor weaken the geometry gates.

`Evidence/NativeLayout/comparison.md` groups the paired results by warning, panel and viewport. `actual.json` and `control.json` contain hashes, coverage, commands and first witnesses. `problems` counts affected repaints once per category; `byControl` counts individual intersecting draw pairs. `*.draws.jsonl.gz` has one record per repaint (including scroll pages). Rectangles are `[x,y,width,height]` in top-left logical coordinates; multiply by `scale` for pixel coordinates. `visible` is included when clipped. Use `id` to pair witnesses across runs.

This is a managed draw and command geometry test, **not a Unity render or an actual mouse event**. It uses a settled camera, pinhole projection, static actor/wound transforms, a 16-unit scroll gutter and controlled scroll offsets. It does not prove font rasterization, wrapping, skin metrics, focus/input capture, time interpolation, cloth placement or pixel-perfect visibility. Overlapping text rectangles are risks, not measurements of glyph contact. Centre routing demonstrates the requested action, not whether the simulation will authorize it. The sample distribution is targeted, not a gameplay frequency estimate.
