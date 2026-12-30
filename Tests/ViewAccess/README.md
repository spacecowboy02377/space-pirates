# ViewAccess — Flight HUD regression check

From the project root with the existing `Playtest/node_modules` and Chrome (`GAME_BROWSER` may override):

```sh
node --test Tests/ViewAccess/probe.test.mjs
node Tests/ViewAccess/check.mjs --flight03
node Tests/ViewAccess/check.mjs --flight03 --shots --loss
```

`--flight03` starts the existing standalone milestone with `--no-browser`, loopback port `39424` and a new `Evidence/ViewAccess/Flight-03-*/saves` folder. It waits for that child’s startup banner, and kills only that child on exit. No fallback. Alternatively, for a **separately started disposable QA copy only**, pass its explicit root URL in place of `--flight03`:

```sh
node Tests/ViewAccess/check.mjs http://127.0.0.1:39424/ --shots
```

The URL mode controls a fresh browser page, never starts/stops the supplied server, and cannot verify its save location. **Docking writes a save. Never use a live game.** Both modes restrict traffic to that one loopback origin and its `/flight` socket. They use one fresh, muted headless Chromium page; no game patches, synthetic packets, microphone or developer clock. Graphics are set to Lean via the menu. A normal run takes three solo launches of Secondhand Ghost, four hands. Do not run concurrently on the same save folder.

- Quick run: dock / Trade, Chart and Options, market, boarding / Crew / surrender terms, Gun / Gunnery, breach with manual watch, placing the robot and Chart during the autonomous repair. Actual depot selection uses the wheel and a mouse click on the last row. Destructive terms and purchases are hit-tested, not executed.
- `--loss` keeps the damaged ship under fire, checks the loss overlay with the Chart open, tests whether Repairs can still be opened behind it, and clicks Relaunch. It can wait up to 150 s for loss.
- `--shots` adds three PNGs (800×520 repairing with Chart, 1280×720 gun, 2560×1080 boarding) and approximate contrast reviews. No screenshots by default.

`Evidence/ViewAccess/<run>/layout.json` stores each viewport, named stage, visible text/font/rectangles, control dimensions, hit failures, focus path, input results and any errors. The runner resizes the *same live screen* across the three viewports. It probes enabled button centres and horizontal 10%/90% points; each initially clipped `#choices` row is scrolled into view and restored before paint. Edge hits on scroll rows are separate probes, not a count of simultaneously visible defects. Geometry uses rounded CSS pixels. Contrast is the nominal foreground against the median pixel immediately above and below a DOM text range on the real framebuffer, not an audit of individual glyphs, shadows or dynamic backgrounds. `<10px` label and `<24px` hit-size warnings are triage thresholds, not standards verdicts.

Exit `0`: completed with no hard findings or browser errors. Exit `1` with `complete:true`: check per-frame `flags` (overlap, blocked hit, clipping, focus escape, contradictory prompts) or `errors`. `advisories` capture size, missing pointer Options and estimated low contrast for manual review. `complete:false` or a thrown exception means a scenario did not finish, not a pass. The saved baseline is intentionally red: see `Evidence/ViewAccess/REPORT.md`.
