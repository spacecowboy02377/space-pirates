# Flight clock and slow-reader audit • 56

**Result:** All six stock suites passed on [Review56H](Review56H/snapshot-check.json) (`Bridge.cs` `cf6a18667c81`, `Program.cs` `52cb855b3e42`). All 57 tracked input hashes still matched at verification. The prior clock freeze was not reproduced. A stalled host tab can show old information while online play continues; solo pause, not slow rendering, actually stops the clock. We found a temporary full-capacity reload failure, with no evidence of a stranded lease or lost payment in those cases.

## Timers and player impact

- [slow](Review56H/slow.json): stopped reading the host for 16.071 s. A healthy crew member saw 162 snapshots over 483 ticks (10.02 snapshots/s; longest gap 111.8 ms). The server, not a client timer, closed the silent uplink after 12.006 s. The observer saw the deck change 157 ms after the burst began and heard only the valid synthetic voice. On resuming, the host view jumped 457 ticks; all 457 denied orders were accounted for and no stale voice replayed.
- [wall](Review56H/wall.json): the earlier [blocked writer](../before/wall-failures.json) had stopped all polling. Now the peer advanced 396 frames in 13.256 s, with 851 polls. Maximum absolute end-of-test clock error was 27.7 ms across host, solo, hitches and backpressure. Air depletion and the 3+15 s repair passed.
- [faults](Review56H/faults.json): all seven cases ended with no concurrent or surviving writes. Injected read/write exceptions were expected. [solo](Review56H/solo.json): pause held tick 6, purchases survived blocking/close, reset freed the lease, binary and oversized orders were not executed.
- [bridgefix](Review56H/bridgefix.json): 67 checks across eight suites, matching player hashes and 15 paired child starts/exits. [churn](Review56H/churn.json): 60 resets and 60 orderly replacements, no retries; all ten refills succeeded. Another 24 replacements passed inside BridgeFix. [Input replay](Review56H/input/controls.json) passed 73 cases; [actual handler messages](keys.json) on a stalled socket selected the correct F action and did not arm E/Q from off the helm.

## Reproducible issue • low severity

Keep seven tabs open. Dock the eighth with a 16 KiB receive buffer and one-message queue, stop consuming for 2.2 s, send close 1001 and delay draining 450/800/450 ms. Request a replacement after the save lock disappears, before the close reply. [Stock](Review56H/admission.json) refused 3/3 first attempts (HTTP 403); waiting for the reply worked. Flight shows “Local flight deck unavailable” until manual reload (`Playtest/src/flight.js:61–93`). The closing bridge releases its lease but allows up to 1,000 ms for a pending write (`Playtest/Host/Bridge.cs:199–210`). `Program.cs:31–41` waits only 150 ms for admission and returns the old slot after the close reply.

**Tested option:** change only the admission wait to 1,250 ms. A [disposable copy](Review56H/compare.json) accepted all three on the first attempt, kept the eight-tab cap and preserved the bank. Genuine ninth-tab rejection slowed from 158 to 1262 ms median. Across revisions: 24 stock first-attempt refusals in 24 overlaps; 21/21 candidate successes. No patch applied. No command replay or automatic reconnect needed.

## Non-passes retained

- [Older churn](../final/churn.json) had two resets needing three retries total. That precise reset failure did not recur; the overlapping orderly-close reproducer above is distinct.
- [D recovery](Review56D/bridgefix.log) timed out after five seconds awaiting docking at frame 554 (`Tests/Recovery/recovery.py:392`). Despite an empty failure list, it was incomplete, exit 1, 65 checks. The cause and that sale’s outcome remain unknown; later full recoveries passed. [Three return probes](return-probe.json) reached the same coordinates and reloaded 424 credits. One banked while reading was stalled for 2.5 s. Do not mask this with a longer timeout; capture dispatch, save and send times if it recurs. [Initial comparison](compare.json) stopped before launch on input drift and is excluded.

## Scope and disposal

[Verification](verification.json) • [source hashes](Review56H/source-sha256.json) • [JS hashes](Review56H/quick-sha256.json). Stock `python -B Tests/ClockFix/run.py <suite> --out Review56H` ran in a hash-checked scratch snapshot. Four suites used real disposable Kestrel hosts; `wall` and `faults` use the actual bridge with scripted sockets. All observed listeners were ephemeral IPv4 loopback, isolated saves only. Across 48 suite runs and supplemental probes, 179 listener observations used 178 distinct ports; none remained listening. No surviving test children or scratch directories. All completed lease checks passed. Deliberately terminated child code 1 is distinct from suite failure. No production or shared test edits; no Unity, WebGL rendering, public network, user saves or microphone tested.
