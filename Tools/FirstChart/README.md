# First voyage · offline field card

`Docs/First-voyage.html` is the entire reader. Open it as a local file; no game, server or network access required. The optional links in the footer resolve next to the file in `Docs/`. Scripts disabled? All stops and readings remain visible in document order.

## Reproduce from the project root

- `python -B Tools/FirstChart/build.py` uses the pinned, already reduced frames in `Evidence/FirstChart/Frames`, the project’s current `Art/Insignia/framed.svg` and Flight’s existing Fontsource files and licences. `--check` instead compares the result to the delivered HTML without writing.
- `node Tests/FirstChart/check.cjs` uses the project’s existing `Playtest` copy of `playwright-core` and installed Chrome (`GAME_BROWSER` overrides the path). The test opens an isolated copy using `file:`, offline, with graphics acceleration and WebGL disabled. `--proof` adds a fresh `Evidence/FirstChart/check-*` directory with page-only screenshots and the output digest. No player, saves or QA harness are run.

## Refreshing a frame

QA output paths are mutable. Do **not** run tests to recover old files. The source names and original PNG digests in `plates.py` refer to reviewed copies, not necessarily the files currently at those paths. The menu uses the default fictional Solo callsign. The market, course, cutter, receipt and Gunnery plates correspond to `BridgeDeck/release/voyage.json`; the disabled example to the named Plunder run’s `match.json`; the duel, terms and promotion to the successful acceptance trial in `QA/Prize.json`. Those are separate Flight Test sessions, not an uninterrupted recording or a Unity claim.

To prepare a replacement pack, use a separate workspace with an empty destination. Copy reviewed PNGs into a private flat scratch directory first. Inspect the HUD, exclude personal data, compare against the relevant trial, and update the source hashes and native-pixel rectangles. `python -B Tools/FirstChart/build.py --freeze DIR` (Pillow with WebP) validates those copies before creating a **new** pack. It refuses to overwrite an existing pack. The reduced view and its two lossless detail crops always come from one frame. Re-run the checks before publishing.

The instructions use `Session/FirstWatch.cs`, `Instruments.cs`, `Panels.cs`, `Telemetry.cs` and the rules in `Simulation/Exchange.cs`, `Navigation.cs`, `Prize.cs` and `Population.cs`. Check these and `Playtest/src/flight.js` again when bindings, limits or terms change. Keys are printed as `[key]` and UI labels as `*label*` in `stops.py`.
