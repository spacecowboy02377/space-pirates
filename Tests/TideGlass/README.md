# TideGlass — Flight HUD layout checks

From the project root, using the existing `Playtest/node_modules`, Chrome (`GAME_BROWSER` override), .NET and an offline `Evidence/Builds` stage:

```sh
node Tests/TideGlass/check.mjs --sweep
node Tests/TideGlass/check.mjs --full
```

Default input `Stage-H`; use `--stage=Stage-I` (or another standalone stage name) for integration checks. The runner copies the stage to a unique scratch folder, replaces only `Flight/index.html` and `Flight/style.css` from `Playtest/src`, then starts **its own** `dotnet` child with `--no-browser --port 0` and a new `Evidence/TideGlass/<run>/saves`. It rejects game URLs. One muted headless Chrome page, no audio input, no external requests or sockets. It never joins or hosts a match, alters a bundle in place, injects game state, or uses a user's saves. Run sequentially. The private stage is removed after each run.

- No option: menu tabs including numbered berth (no network submission), immediate dock and Chart, pointer Options, Gun and Gunnery after aim trim. Captures 800×520, 1280×720 and 2560×1080. `--sweep` also exercises intermediate aspect ratios, the other ship panels and stations, and a long callsign.
- `--full`: reuses `Tests/ViewAccess/check.mjs` scenarios with **our own** isolated host/page/output. Tests docking, scrolling to the last deposit, Options, market, boarding and terms, gunnery, breach, repair progress against Chart, natural loss and Relaunch. Allow several minutes. No purchases or prize decisions.
- `layout.json`: unfiltered ViewAccess frames, including per-control hits, errors and selected framebuffer contrast estimates. `checks.json`: layout findings and separate launch/focus findings (the source of those messages and the focus controller are runtime JS, not CSS). Exit `0`: clear. `1`: layout/browser failure or incomplete scenario. `2`: only launch/focus issues remain. A previous staged runtime can retain these findings even after the client source changes. A clean layout result is not a clean runtime verdict.

The tests require at least 11 CSS px for life support and aim, 12 for the alarm, 10 for secondary labels, 24×24 targets, a clickable Options button, unobstructed repair progress and clearance around the central sight. The 4.5:1 radar check is an estimate from adjacent framebuffer pixels, not a general accessibility certification.
