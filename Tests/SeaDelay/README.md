# SeaDelay · Solar Cutthroats session timing

Offline, deterministic `GameSession` A/B test. All generated files are confined to a new `Evidence/SeaDelay/<label>` folder. The optional patch is applied only to disposable source copies there. The runner does not restore packages or run a project, transport, build service, game client or Editor. It uses the installed `dotnet` host, SDK 8.0.408's Roslyn and net8.0 reference pack 8.0.15; Python 3.10+ and `git apply --no-index` for the candidate. Tested with .NET 8.0.21 on Windows. No external data or credentials needed.

From the game root, use fresh labels (existing folders are deliberately refused):

```text
python -B Tests/SeaDelay/run.py check-base --guards
python -B Tests/SeaDelay/run.py check-private --guards --candidate
python -B Tests/SeaDelay/run.py check-again --guards --candidate
python -B Tests/SeaDelay/verify.py check-base check-private check-again
python -B Tests/SeaDelay/stats.py check-base
```

Run commands separately: **the stock run should exit 1** for the reproduced display faults, with all five guard programs reporting 0. A harness error, incomplete files, failing guard or source drift is not the expected red baseline. Both private runs and the final comparison must return 0. For a short witness, use `run.py <new-label> --smoke` with or without `--candidate` (no distribution data). For the supplied full evidence:

```text
python -B Tests/SeaDelay/verify.py baseline private replay
python -B Tests/SeaDelay/stats.py baseline --json
```

`verify.py` checks the full matrix, source hashes, exact stored file hashes, private compilation delta, unchanged orders/timing/dispositions, witness, identical guard logs and byte-for-byte candidate replay. `--out <unused-stem>` saves both summaries as JSON in `Evidence/SeaDelay`. Only use `--archive` after source changes: it still checks the saved outputs, but cannot attest the current checkout. Keep Python assertions enabled. `stats.py` prints min/p50/p95/max in milliseconds, by fixed then jittered profiles; percentiles are nearest-rank, rounded to 0.001 ms. No claims of confidence intervals from these phase sweeps.

## Harness and recorded units

- `SessionLink.cs`: two independent ordered paths per guest. Clone actual `Send` bytes, schedule on a priority queue, deliver to the other `Receive`. No packet fabrication, loss, delay injection into real connections or world edits in the timing study. A playing host and real guest `Instruments` stay in memory. `Host.Tick()` runs every 100 U; the game broadcasts every third tick. Incoming packets due together follow send sequence; the tick wins ties, then deliveries, then scripted controls. `View()` is read on deliveries and controls, sampled after the same-time batch. Immediate admission snapshots are separate from periodically published frames.
- One **U = 1/3 millisecond**. `events.jsonl` uses `u` for absolute event time, `f` for the host tick, `sent` for send time, `seen` for guest snapshot tick, `origin` for a station stamp, `age` for its host-side tick difference (`-1` if untagged). `trials.jsonl` contains one main voyage plus its independent comparisons per line; `times`, `response`, `early`, `postAfterPress`, `InputDelays`, `FrameDelays`, `SnapshotGaps` are U; RTT, spread, phase and gap are ms. `gap=-1` denotes pressing on the confirmed station cue. `-1` for absent optional timestamps/ages means not sampled or not applicable. Tickets from actual welcomes are never logged; their values do not enter the clock or verdicts.
- `Trial.cs`: fixed and per-packet jittered paths for RTT 60, 120, 200 ms. Twenty phases 0…95 ms in 5 ms increments, same seed for each matched comparison: `3001 + 67*phase + 443*rtt`. Seed each link with `seed + 17*peer`, times `2654435761` up or `2246822519` down (32-bit wrap); xorshift32 `(13,17,5)` modulo `2*spread+1`, subtract `spread`. Delay is RTT/2 plus integer variation ±8/15/25 ms or zero variation. Do not deliver before the preceding packet on that path. Bounds are test scenarios, not internet measurements.
- `Voyage.cs`: captain and officer, Crew and Voyage log, helm, held movement, brake, claim/reclaim, held UI control, legal cannon and lance shots, retaliatory breach, R, installation, hands-free switch, autonomous seal. No direct writes into the simulation. `Chords.cs`: 4 then Space on separate trips at fixed offsets and on first actual Starboard 1 + Ready. If refused, wait 500 ms after the denial for one **manual** retry; if it expires, press again on the next published frame. `TimingEdges.cs`: opposite arc, double tap, first open tick, two presses across release and overlapping post changes.
- `run.py --guards` compiles the existing version, held input, authority, cooldown and station-race programs unchanged against the same private game copy. It never invokes their normal runners or outputs. `VersionGate` also builds the copied game at language version 9 without test global usings. `StationRace` uses its single-CPU setting in the temporary test process. Only the dedicated compatibility checks exercise version edge cases; no synthetic inputs from these checks are included in latency samples.

Results: [report](../../Evidence/SeaDelay/Report.md) · [comparison](../../Evidence/SeaDelay/verified.json) · [isolated patch](candidate.patch). This is shared C# readout availability, not OS/device-to-photon performance, a renderer test or live network quality.
