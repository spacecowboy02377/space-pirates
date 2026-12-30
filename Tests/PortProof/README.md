# Flight-04 · offline Windows player gate

Run from the game root with a **trusted, fresh local** stage. Use the directory containing `SolarCutthroats.exe` and `Flight/`, or an extracted Flight root containing `Builds/Playtest/` and `Docs/`. No build, download, package check or public listener is involved.

```sh
python -B Tests/PortProof/run.py --stage=Evidence/Builds/Stage-P
python -B Tests/PortProof/controls.py --stage=Evidence/Builds/Stage-P --browser
python -B Tests/PortProof/run.py --stage=Evidence/Packages/Release04B/Run --interruption
```

The first command is the gate. Exit 0 means all probes passed. The last output line gives the new `Evidence/PortProof/run-*/report.json`, including stage, served digests, per-host PID and teardown, save values, frame observations and guide location. A failed probe exits 1 and preserves the failing phase, logs and any available screenshot. Keep each run separate; nothing under `Evidence/QA` or `Evidence/GuidePack` is written.

The second command checks the gate itself: the real binary must report an absent script (404), exit on missing index, and refuse an occupied port without contacting the sentinel. `--browser` adds a launch with `surface/Earth.png` removed. These expected failures have their own reports; the controls exit 0 only if the errors and cleanup were observed.

The optional third command targets a fresh **single-file player**. It runs Reembark's real two-hull purchase and restart test under the private Windows job. Do not run other Reembark jobs on port 39513 at the same time. The test holds movement while the owned player is terminated, tries Reload before the port comes back, and requires the original save guidance, a working keyboard retry, and no navigation. After an explicit restart it checks both refits, menu-only reconnection and neutral controls for 30 ticks. See `solo.json` and the screenshots in the new run directory.

## What runs

- A disposable copy of the executable, its runtime files and Flight site starts with `--no-browser --port 39494 --saves <absolute disposable folder>`. An exclusive bind precheck and listener PID, executable and argument checks precede requests. The menu, script and CSS must match the served copy.
- `Tests/Flight/loopback.py` tests HTTP and WebSocket boundaries, shopping, pause and combat. A new process with that same private bank must restore hull 05's kit and 165 credits. Normal WebSocket close (1000) must release the lease immediately and permit re-entry.
- `Tests/GuidePack` checks seven cards and opens isolated copies offline. Bare stages like Stage-P have no manuals, so this step **uses and reports the workspace Docs**, not purported packaged docs. An extracted root or a stage with Docs uses only those documents.
- A separate first-time save directory and temporary Chromium profile exercise the served bundle. `player.mjs` uses the fast `Playtest/qa/voyage.mjs` keyboard route rather than invoking its shared-output writer. It checks portraits, four solo launches with starting credits and gear, HUD-free WebGL captures, combat, stations, movement, panels and F1. Closing a live tab must release hull 24; a new connection must actually reacquire it.
- Processes are assigned to private kill-on-close Windows jobs before resuming. Pinned hosts are intentionally terminated after client checks (`stoppedByHarness: true`, typically Windows exit 1); that is distinct from an unexpected launcher exit. The port must rebind after each host. Copies, profiles and saves are removed even on probe failure.

Requires Python 3.11+ with `psutil` 6+, `pywin32`, `Pillow` and `websockets` 15+, Node 20+, the existing `Playtest/node_modules/playwright-core`, and installed Edge or Chrome with WebGL 2. Edge is preferred; `GAME_BROWSER` overrides the local executable. Framework-dependent stages also need their installed .NET runtime. No multiplayer, microphone input, ordinary saves, package integrity certification or native Unity testing.

## Longer optional game routes

`python -B Tests/PortProof/voyages.py --stage=Builds/Playtest` runs six menu layouts, four 1080p High raids, stations, a full mining and port sale, and all four prize drills. It runs each probe on its own throwaway copy of the save bank. Pass a fresh release extraction instead of `Builds/Playtest` to verify a packaged build. Each run gets a unique `Evidence/PortProof/voyages-*/` receipt and `Frames/` folder. `summary.json` binds the receipts and captures to the served script, page, style and executable digests. Default: no multiplayer.

**Optional private test:** append `--private` only on a trusted network. This temporarily opens the regular LAN game listener on a random port protected by a new random crew code. Two local peers connect to 127.0.0.1. The officer uses generated test audio; the probe requires a verified fake capture device. No physical microphone. Keep port 39494 free and do not run these checks together. Do not change firewall rules. To run the receipt controls, set `VOYAGE_FRAMES` to the resulting `Frames` directory, then run `python -B -m unittest discover -s Tests/PortProof -p test_voyages.py`.

The longer test prefers installed Chrome; `GAME_BROWSER` overrides this. Both launchers provide a disposable Windows home with its own isolated `AppData/Local` and `AppData/Roaming` subdirectories. A disconnected AppData tree can stop Chromium before a page is visible even with a fresh Playwright data directory.
