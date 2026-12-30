# BerthChoice • numbered crew admission (69)

From `D:/space pirates` in Git Bash, with installed Chrome (or `GAME_BROWSER`), the existing `Playtest/node_modules`, .NET 8 SDK and frozen Stage-M:

```sh
node Playtest/qa/berth-choice.mjs
# Use the run folder printed above; no server or browser needed for replay.
node Tests/BerthChoice/check.mjs run-XXXXXX
node Tests/BerthChoice/check.mjs run-XXXXXX --expect-open
# Optional: regenerate the archived contact sheet (local Python + Pillow, Segoe UI).
python -B Tests/BerthChoice/sheet.py
```

- `0`: all acceptance gates pass, or the **explicit** archival check verified the known counterexamples. `2`: the exercise completed, but UX gates are open. `1`: fixture, evidence or gameplay invariant failure. The default run and replay do **not** count observed bugs as passes. See [the tested paths and findings](../../Evidence/BerthChoice/Report.md).
- No arguments to the live run. It checks the exact Stage-M hashes, compiles only `Host.cs` against that DLL, binds its own `127.0.0.1:39479` Flight process (`--no-browser --saves <fresh absolute directory>`) and an ephemeral loopback-only match socket. It will not attach to a running server. Only its own children are stopped; both addresses must rebind after cleanup. A new run goes under `Evidence/BerthChoice/`. The temporary SDK output and headless profile are removed. The only credential is a random, per-run test code; screenshots show the masked field. No audio actions, device permissions, downloads, package feeds or live saves.
- `Host.cs` creates a real Stage-M GameSession. Like Armada, the fixture substitutes only an explicitly loopback-bound listener for the normal wildcard host binding. Supporting hands enter via in-memory GameSession requests; they are human-class seats, not a dozen renderers, human volunteers or load clients. `World.Hit` sets up the two damage events after spawn protection. Normal orders board, surrender, accept, appoint, release, sail, occupy a gun and relaunch. Rules, IDs, errors, timers and snapshots are not fabricated. This is not a combat or TCP capacity benchmark.
- Each independent guest gets a fresh headless browser context. Only the **new tab** workaround shares a profile with its failed correction. Playwright uses ordinary controls and passively reads the shipped client's bridge traffic; the test does not replace fetch/WebSocket, send guest packets itself, edit game state from the browser or instrument the bundle. `report.json` records the requested ID, visible controls and error, guest admission or idle frame, and independent host roster. The three observations are asynchronous; frame numbers/speeds can differ slightly. The acceptance check compares identities, hull, rank, room, station and the unaffected hands, not display names or position in a list. It also checks screenshot hashes, the served bundle, no external requests/binary traffic, no uncaught exceptions and isolated teardown.
- `check.mjs` uses observed hull and hand IDs, not the example numbers from the report. The pin deliberately prevents silently testing a different build. Do not refresh it just to turn a red test green. To test a future candidate, review the intended stage and hashes together and retain the original evidence for offline replay.
