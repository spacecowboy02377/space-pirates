# Flight controls and modal focus

**Passed:** [FrameTime Controls](controls.json) (73 cases), [FlightFocus](focus.tap) (20/20), `Playtest/qa/recovery.mjs`, [LinkRecovery](link.tap) (14/14). No browser tests skipped.

| Input | [Before](before.json) | After |
|---|---:|---:|
| Full throttle, D for six seconds at 1 FPS | 72/180 turning ticks | 180/180 |
| Same at 2 FPS | 144/180 | 180/180 |
| 98 ms D tap between 5 FPS draws | 0 ticks | 3 ticks |
| Hidden for 13.214 s without blur or key-up | 34 turning ticks; 7 stale moves after return | 7 turning ticks; neutral at 206 ms; no stale moves |
| Blur followed by hide | 7 turning ticks | 7 turning ticks; one neutral at 205 ms |

Each hull (02, 05, 10, 24) matched its own 60 Hz final position exactly at all 16 sampled rates from 1 to 240 Hz. All five tap rates now yielded three ticks. The controller publishes movement edges immediately and renews nonzero movement every 80 ms, independent of drawing. It leaves the host's 12-tick timeout unchanged: a stalled JS thread is not a slow renderer and must still time out.

The Chromium checks use trusted keyboard and mouse input, virtual time, controlled draws, the source HUD and actual orbit event handlers. They exercise modifier key-up, opposite axes, helm/foot E, trim, blur, visibility, interrupted and normal pointer release, Options, loss during Options, F2, server/seat disappearance, socket closure and explicit restart. The ViewAccess layout probe found no blocked or offscreen modal buttons at 800×520, 1280×720 or 2560×1080. Options starts at Resume, wraps Tab both ways and restores focus. Signal lost suspends Chart and takes focus until Relaunch is available; returning focus or receiving a late frame does not reconnect.

## Reproduce from project root

```text
python -B Tests/FlightFocus/regressions.py
```

`--controls` runs only the original FrameTime JS scheduler and its C# Controls replay. `node --test Tests/FlightFocus/check.mjs` runs just the new browser suite. The wrapper uses local Roslyn, temporary outputs and byte-identical copies of the older browser runners to avoid replacing other evidence. It needs the existing Recovery input fixture, local Playtest dependencies, .NET 8 SDK and Chrome (`GAME_BROWSER` override). [Original scheduler traces](before-traces.json) and `before.json` are the pre-fix run, not overwritten on reruns.

No live server, real microphone, save, shared build or Unity process. Browser transport, visibility transitions and world snapshots were simulated; the full-turn replay used the actual non-engine session and simulation code. These are source-level offline checks, not a GPU or deployed-player benchmark.
