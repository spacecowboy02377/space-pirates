# FrameTime / Flight clock audit

**Baseline: 17 failed assertions; disposable proposed sources: 0.** The failures overlap across designs and timers; they are not 17 separate bugs. The exact candidate is [proposal/proposed.diff](proposal/proposed.diff). No production edits. [Command and method](../../Tests/FrameTime/README.md).

## Measured effects

| Isolated test | Unmodified public sources | Disposable proposal |
|---|---|---|
| Host UI send pending ~13.25 s | **0 polls, 0 peer frames**, 13.255 s maximum poll gap. First resumed UI delivery advanced 7 ticks. After 34.796 s: frame 653, 8.233 s of air remaining; 12.985 s of active time lost. | 852 polls, 396 peer frames while blocked; maximum gap 20.2 ms. Frame 1043 at 34.793 s. One simultaneous write maximum. |
| Short and long host hitches | 120 ms hitch: 4 ticks across a 152 ms UI interval. Longer hitch: 8 ticks across 1.194 s; **0.902 s lost** by the end. Peer robot stage took 15.929 s. | 8 ticks across the long initial gap, then 24 more across 31 ms of delivered views. Tick debt recovered; peer sealed at 18.719 s. |
| Full throttle, six seconds holding D | All four designs match their own 60 Hz end position exactly at every sampled rate from 3 through 240 Hz, including 59.94 Hz. **1 Hz: 72/180 steering ticks. 2 Hz: 144/180.** Hull 02: 136.137°, 272.273°, versus 340.341° at 60 Hz. | 180/180 at every sampled rate for each design. Hull 02: 340.341° at 1, 2 and 60 Hz. |
| 98 ms D tap entirely between 5 Hz renders | Missed: 0 ticks. 60 Hz: 3 ticks. | 3 ticks at all five tested refresh rates. |
| 13.214 s hidden, no keyup | With blur: immediately neutral; 7 turning ticks. Visibility-only: no immediate neutral, 7 stale non-neutral packets after return, 34 turning ticks total. | 7 turning ticks in both cases; no resumed steering. |
| Basic suit on deck | At tick 900: 0.00011309236 s remains, so the ceiling-based warning can still read 1 s. Tank first zero **and** first HP loss at tick 901. This is a one-tick display/state residue, **not** an extra second of protection. Same pattern for 35/40/45 s kits. | Zero on 900/1050/1200/1350, respectively. HP still first lost on 901/1051/1201/1351. |

### Controls that passed on baseline

- Solo: the sampled pause held frame 33 and 28.900017 s of air for 3.067 s. Host: the client sent no pause on Escape; even direct pause requests did not freeze its clock. Suit empty at 30.057 s since launch on host and 33.110 s on solo.
- Watch bot began deployment at tick 18, freed the worker at 108 and sealed at 558. Exactly 90 + 450 ticks. The live-clock peer observed 3.003 + 14.993 seconds normally; the pending send stretched the first phase to 16.018 seconds. The time loss is upstream of the repair rules.
- No render requests were necessary for peer state: initial snapshot plus 135 at 10 Hz over 405 ticks. Explicit disconnect/rejoin restored the same ID at 405 and 2700 elapsed ticks, but not at 2701. The latter is the intended expiry. This uses a retained ticket, not a page reload.

### Diagnosis and scope of the candidate

1. `Playtest/Host/Bridge.cs`, `Serve` awaits UI and binary sends inline before the next `net.Poll()` and tick. `Network/Wire.cs` checks a 12 s joined-peer idle timeout **before** reading. The measured stall exceeds that threshold. This demonstrates a mechanism for timeout, not evidence that every hidden browser blocks its WebSocket or that real TCP disconnected. The proposal keeps a single pending send, serializes only the latest available view, observes errors and drains on shutdown. It does not make an unresponsive browser render.
2. `Serve` caps **elapsed** time at .24 s each pump, permanently discarding debt. Instead, retain active-host debt, limit **work** to eight ticks per pump and exclude paused time and earlier games. A suspended process still cannot poll while suspended. The separate `Client/Flight.cs` also caps elapsed time; that is a read-only observation, not a Unity test or proposed Unity edit.
3. `Playtest/src/flight.js` only samples axes and renews moves from RAF; `Simulation/Navigation.cs` expires input after 12 ticks. Publish changes on key edges, renew while held on an independent visible-page interval, and neutralize on visibility loss as well as blur. Keep the server timeout. This addresses delayed drawing, not total JS starvation.
4. `Simulation/Damage.cs` repeatedly subtracts float `Dt`, leaving a positive residue. Spend quantized air ticks; damage only the first uncovered tick. No change to robot scheduling, network expiry, hull physics or seat policy.

Evidence: [wall](wall.json), [control traces](controls.json), [simulation](simulation.json), [baseline assertions](failures.json), [candidate wall](proposal/wall.json), [candidate assertions](proposal/failures.json). The tests use offline source and controlled callbacks, not the milestone executable, a live host, or a graphics benchmark.
