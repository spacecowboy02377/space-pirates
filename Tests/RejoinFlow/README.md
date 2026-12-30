# Real browser recovery · frozen Flight Stage-J

From `D:/space pirates` on Windows, with **127.0.0.1:39456 free**, Node 20+, the project's installed `playwright-core`, and installed Chrome (`GAME_BROWSER` can point to the executable):

```text
node Playtest/qa/rejoin-flow.mjs
node Tests/RejoinFlow/verify.mjs
```

The first command takes no arguments. It starts its own `Evidence/Builds/Stage-J/SolarCutthroats.exe --no-browser --port 39456 --saves <absolute-run-directory>` twice, without using the launcher or building anything. The run directory is created empty and exclusively under `Evidence/RejoinFlow/`. Both launches must print their own exact post-bind banner before the browser can use them. An occupied port is a failure, not permission to attach to or stop another player. Only the two spawned children are terminated. The browser has a new profile, Lean graphics, sound off, audio input/output disabled and no private session.

The second command rechecks the most recent run **offline**, including the final real ledger and screenshots. To select an older run, append its `run-…` directory name. A run is complete only if both commands exit zero and `proof/report.json` says `result: PASS`. The JSON contains child PIDs, monotonic millisecond timestamps, binary and served-bundle hashes, observed WebSocket commands and state, screen text, Chrome navigation entries, and diagnostics. PNGs are in the same `proof` directory. `Captain-24.json` alongside `proof/` belongs to the disposable run; it is never copied into an installation.

## What this adds

`Tests/Recovery` uses a real player with direct socket commands, but no browser. `Tests/LinkRecovery` drives Chromium with an offline bridge and simulated closures. This test uses one live tab and real WebGL, HTTP, WebSockets and filesystem saves together. No bundle patches, synthetic packets, socket replacements, injected controls, edited saves, or page reload API. Playwright reads the DOM, clicks the actual controls, presses keys, and passively records wire events. Sending an empty menu heartbeat during shipyard preparation is normal; sending `start` before **Set sail** is not.

1. Set Harrier, Solo, hull **24**, Free sail, five hands. Dock with **O**, go ashore with **G**, walk **W** and buy one pressure suit. Walk **D** and accept Iron run. Check the bank before casting off.
2. **O**, **N**, **Enter**, wait for the pilot, **M**, wait for 84 in the hold. Hold **D + E + W + Right Arrow** until steering, climb, throttle and aim are live. Abruptly terminate the player without stop, key-up, or leaving the voyage.
3. Require one actionable local-disconnect card naming hull 24 and the save boundary. Restart the same executable with the same pinned port and ledger. Observe the still-disconnected tab, Tab to the retry action, then click **Reload flight deck**. Check a real reload with no duplicate history entry and an idle bridge through a menu heartbeat. Re-select the original voyage and click **Set sail** separately.
4. Observe at least 30 simulation ticks before releasing the old keys. Check the first outgoing movement, every sampled pose and steering value, the rendered HUD, empty event feed, pressure suit, pending contract and wallet. Open Trade, re-dock and inspect the Voyage log: one service, no duplicated earnings, mined cargo or receipts.
5. As a separate teardown control, stop the replacement player, inspect the still-interactive vessel selector, then click **Reload flight deck** while the server is absent. The captured Chrome refusal is an intentional characterization of Stage-J, **not** a successful recovery or a desirable UX. No further player is started.

This is solo Flight, not Unity, a private berth rejoin, or a test of the default launcher. The pinned HTTP origin is distinct from the unused private TCP port in the Solo form. Recovery restores a per-hull loadout, not a flight checkpoint.
