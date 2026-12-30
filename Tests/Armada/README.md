# Armada — standalone TCP capacity and handover checks

From `D:/space pirates` with an installed .NET 8 SDK and Python, use a **new** name for each run:

```text
python -B Tests/Armada/run.py check01
python -B Tests/Armada/run.py just-cap cap
python -B Tests/Armada/run.py just-handoff handoff
python -B Tests/Armada/verify.py check01
```

The default runs `cap battle mirror handoff` in separate invocations of one Release build. `cap` is a short unpaced admission/authority control. `battle` and `mirror` are continuous 26 s trials; `mirror` changes ship admission order and reverses the rotating poll/input order. `handoff` is the three-human regression. Exit 0 means selected checks passed; 1 is an ordinary assertion/build failure; **2 is an open walk-to-helm finding**, not a capacity failure. `verify.py original --expect-open` verifies the archived counterexample and requires the finding to be present. The strict verifier does not accept it as a pass.

`run.py` creates `Evidence/Armada/<name>/`, isolates SDK caches, temporary files, objects and binaries there, disables shared build servers, package sources, audit and telemetry, then removes its private build directory. `index.json` records the source file fingerprints, SDK, invocation and per-mode exit codes. No editor, frontend, service, save subsystem or device code is built. No secrets, snapshots or sound samples are persisted.

## What runs

- Uses original `Unity/Assets/Scripts/Simulation/*.cs`, `Session/{GameSession,Direct,Codec,Explain}.cs` and `Network/{Wire,VoicePacket}.cs`. Each guest is a separate `Direct` + `GameSession`. Like Flotilla, the host initializes `Wire.Begin` with a private random code and supplies only a nonblocking `127.0.0.1:0` listener. Never calls `Wire.Listen` or hosting `Direct`, which would bind a wildcard. Wire performs accepts, authentication, framing, I/O and leaves. All world changes go through gameplay commands, admission, ticks or disconnects.
- The host is one of 32 active people. Active counts exclude bots. Frame 3 is the common full roster, after every initial hire has been replaced. The 33rd request targets the ship with eight humans, not an already full crew. Its valid TCP link must receive `Too many connections`, no identity, no frame and no voice. It stays connected through combat until explicitly closed. At turnover the old hand becomes a reserved bot; a fresh new ID plays and fires without taking that reservation. At full occupancy a resume is also denied. After releasing the newcomer the original ID returns as officer on a new link, with ticket rotation and a negative helm check.
- Each connected hand moves at 10 Hz. Inputs are checked against the authoritative axes, not just send success. Three batteries fire seven salvos after launch protection, with the newcomer replacing a gunner for one shot. Four rotating synthetic 50 Hz ADPCM streams check the 54 m boundary, speaker, payload order, decoding, pan, gain, host-local and cross-ship hearing. Transmit is quiet for 100 ms before each deliberate seat disconnect. No waiting for a frame/packet inside the timed loop.
- One process and one simulation/I/O owner thread. Pacing uses a private waitable timer, 60 polls/s and 30 fixed ticks/s. CPU includes all peers, Windows scheduling, .NET work, synthetic generation, checks and instrumentation; it is process CPU divided by wall time, in units of one core. Setup, the separate 2 s idle sample, final drain and JSON writing are outside the load window. Do not treat these numbers as host-only cost, graphics FPS, UI, WAN or device latency.
- `*.trace.json` contains tick start offsets, pump durations, host tick costs, cumulative CPU at each second (ms), occupied remote seats per tick and each peer's `[frame, apply offset ms, age in host ticks]`. Gap statistics use consecutive regular applications **within one TCP lifetime**. Welcome snapshots and the frame-3 setup sync are not periodic samples. The verifier recomputes intervals and counts from the trace. `*.json` also reports events, per-peer coverage, roster, voice, gameplay and pacing; distributions are min, mean, p50, p95, p99, max.

## Isolated transition test

`WalkToHelm.cs` compares identical D+W commands received before departure, queued in Direct before departure but flushed after it, submitted before the promoted client has received its new role, and sent after the client has seen the helm. The client sends neutral on the next snapshot; the ship is observed for 30 further ticks. The two controls separate input already cleared by the handover from a valid new helm command. No packet replay, forced delay, state editing or fake disconnect is used. `battle.json` and `mirror.json` include `walkToHelm` observations for the live symptom as well.
