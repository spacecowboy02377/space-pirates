# Flight host clock and backpressure contracts

Windows, .NET 8 SDK/runtime, Python 3.11+ and `websockets` 15. Run from the game root in Git Bash. Use a new simple name instead of `local` to retain previous traces:

```bash
for suite in faults solo slow wall bridgefix churn; do
  python -B Tests/ClockFix/run.py "$suite" --out local || exit 1
done
```

Each command stages the input files, SDK selection, build artifacts and test saves in its own temporary directory (`TMPDIR` or `Evidence/ClockFix`). Only JSON reports remain in `Evidence/ClockFix/<name>`. No published player, user save, Unity editor, browser, microphone, external peer or network restore is used. The real player is launched with `--no-browser --port 0 --site` and explicit `--saves` paths. A test uses only the loopback endpoint reported by its own child. The driver terminates that child at the end, so a recorded child exit code of 1 is expected. Check the **suite** exit status, not that child code.

- `solo` runs the unmodified server. It tests binary/control separation, a fragmented 4096-byte pause, true solo freeze/resume, a backed-up reader, a burst larger than the input channel, banking while blocked, purchase immediately before a 1001 close, TCP reset and reuse, and rejection of an oversized fragmented order. The reader drains buffered frames to observe the actual close reply.
- `slow` uses the same Kestrel, Bridge, Direct, Wire and sessions. **Only the temporary Wire listener** is constrained to `127.0.0.1:0` and prints its assigned endpoint. The regular LAN listener binds wildcard addresses; do not run this host case on a normal executable. The host UI has a small receive window and stops reading for 16 seconds. A normal crew tab observes snapshots, command effects and generated PCM. A second crew tab joins via an ephemeral loopback relay which stops forwarding its uplink only, while still draining incoming TCP data. The latter must see a close from the host, not time itself out. Requiring a >360-tick gap between consecutive host views distinguishes real backpressure from kernel buffering. Each intentionally denied host order increments the notice sequence. The last order must move the captain to deck.
- `wall` links `Tests/FrameTime/{Checks,Wall}.cs` and runs only the wall-clock contracts. This uses a scripted socket and an in-process session pair, not TCP. `faults` adds slow mixed text/voice writes, a switch while repaying a hitch, read and both kinds of write failures, cancellation and a close that never drains. It measures clip age at **send start**, not at playback. No audio is persisted.
- `bridgefix` builds the unchanged DIRECT and offline projects in isolated artifact folders. It runs all eight unmodified `Tests/BridgeFix/check.py` suites against the new DIRECT build. `Evidence/BridgeFix/Flight` and the historical private `red` baseline are copied solely for the existing reload and upgrade fixtures. All suites require complete reports, matching player hashes, paired child starts/exits, and no remaining lease files.
- `churn` repeats Recovery's eight-tab admission and immediate reuse test ten times, recording all TCP resets, orderly closes, retries and timings. The intentional ninth-tab refusals are controls, not retries.

These are server tests, not measurements of WebGL rendering, the native player, JS input timing, or public LAN traffic. An OS-suspended process cannot poll during suspension.
