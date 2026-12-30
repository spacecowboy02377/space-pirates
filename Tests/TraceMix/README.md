# TraceMix — capture what reaches each sound client

From the game root, using Python 3.10+, installed Roslyn, the .NET 8 reference pack/runtime and Node:

```sh
python -B Tests/TraceMix/run.py             # record current and isolated controls
python -B Tests/TraceMix/run.py --verify    # recompute checks from archives; reject changed inputs
python -B Tests/TraceMix/run.py --verify --strict  # exit 2 if live lost a cue
```

Only a test executable is compiled, directly with `csc.dll` in a disposable directory under `Evidence/TraceMix`. No game build, package restore, Unity, browser, sockets, audio device or saved game. `Tests/Soundings` provides the local WAV device adapters, not its scenarios. This tests dispatch and admission, not perceived loudness, rendering, mute, voice chat or the general SoundDeck mix.

## Trace

`Trace.cs` sets initial separations, then uses the current `Instruments.Press` → `GameSession` → `World.Act` and tick paths. No event text is supplied by a fixture. Fire changes the selectors before delivery. Each terminal observation uses the actual spent bolt, owner, frame and contact position. The host's in-memory frame callback drops selected packets and delivers accepted ones twice. The 3/6/9/12/15/18-tick schedules exercise both sides of the 12-tick gate. All listeners receive the same authoritative world. Decoded `shots` are checked against the launch records, separately from `events`: a short laser can arrive entirely as signals, an active missile can outlive its launch signal, and a wound may roll out while its gunner receipt remains. `low-air` advances the real leak through an omitted idle interval.

`*.jsonl.gz` contains terminal observations and received worlds with listener readings. `*.flight.jsonl.gz` contains Flight readings at the matching frames. `calls` is before allocation (a second copy of the current managed Draw selection path, or a forwarding JS `play` wrapper); `starts` records actual transient sources after allocation; `retained` is this packet's surviving starts, including same-packet trimming. The actual `Soundings.cs` and `audio.js` run unmodified. A second draw of a packet must add no requests or sources. Both clients must agree on names, times, gains, pitches, pans and low-pass cutoffs within floating-point tolerance. Filter Q is device-specific. Use the ring delta and pan as well as pitch: opposite contacts can share a pitch.

## Controls

`report.json` summarizes the runs and identifies any evicted signals alongside the corresponding retained voices. `inputs.json` hashes sources, local clips and uncompressed tapes. Each control replays the same commands in a separate test compilation with one change to a temporary simulation input. No correction is applied to game sources.

* `live`: current sources. `labelsOff`: restore only the two prior launch/contact `Say` calls from the removed lines in `Tests/ImpactRead/impact.patch`; leave misses and today's mount rules intact. Exact per-client readings must match.
* `withoutMiss`: omit just the expiry notification. It consumes a serial, so subsequent pitch variation can change even without a selection change. Match physics excluding opaque allocation IDs.
* `priority`: test-only `World.Say` alternative. On overflow, if the head is at most 12 ticks old, remove the oldest text-only miss first (possibly the incoming one); otherwise evict normally. Preserve the 24-entry cap, ordering and uncontested miss notices. The trade-off is loss of a miss notice under pressure. This is not a pitch fix.

`broadside` and `broadside-fast` use identical four-hull fire with no filler commands; only delivery cadence changes. `miss-ring` deliberately adds 23 valid spot commands to isolate a launch at the head; `miss-quiet` is its unfilled counterpart. A disappearing clip **before** `calls` is not voice stealing. In contrast, the two drive requests merging into one start is normal same-side clustering.
