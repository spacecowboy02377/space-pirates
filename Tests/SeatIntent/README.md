# SeatIntent — direct guest handoff

`candidate.patch` is a unified diff against the frozen inputs in `Evidence/SeatIntent/inputs.json`. It was applied only inside private copies. It contains `Session/{Codec,Instruments}.cs`, `Simulation/{Fleet,Navigation,Prize}.cs`, and `Client/Flight.cs`. It does **not** patch GameSession, the web bridge, flight.js, or any shared test. Coordinate the proposed protocol 3 → 4 change with other wire changes: a v3 host would silently ignore the new precondition. Rebuild both ends together.

## Rules

- A guest remembers **one expected destination**, not a list of actions. The ship, hand, position, camera and economy still come from the host snapshot. Repeated quick keys advance from the last requested slot using the existing finite occupied-seat scan. A per-request secondary key prevents a prior panel click from becoming a different post's F.
- Commands go immediately through `GameSession.Input` and the normal codec. Guest station and contextual orders carry an optional `Order.at` precondition for ship, aboard, docked state, room, slot, station revision and originating snapshot tick. `World.Act` checks it before the normal action handlers; it grants nothing. Untagged local/raw orders are unchanged. This is a stale-input guard, not anti-cheat. A successful station change or `Return` (including disconnect) advances the hand revision; refusal does not. Follow-ups can therefore neither use the old post nor match an old occupancy after leaving and returning.
- The host accepts ages 0–9 simulation ticks inclusive, not future or negative timestamps. At 30 Hz with a snapshot every three ticks, this is three snapshot intervals. A chained request cannot renew the original timestamp. **Only confirmation** may use one additional snapshot: a command accepted just after the tick-9 broadcast first appears at tick 12. No action is buffered or automatically replayed.
- Pending gun F is a reversible local ammunition selection. Fire, mark and a specific hatch touch are real orders using the original lock and current aim. The host rechecks the target, arc, ammunition, cooldown, hatch and proximity. Superseded intent, an invalidated target, occupied posts, refusal, expiry or changed admission do not fall back to a different role. Ambiguous pending E from one mounted role to another is dropped; fresh E still dismounts. This differs from older StationRace instrumentation that expects a stale E packet to be emitted and then rejected. Already-transmitted stale E is rejected by the host.
- `Flight.Info` is refreshed on a replacement guest world, rather than using the preceding frame's cached binding. Dock/cast-off follow observed state. G while already docked still opens Trade immediately as KeyParity requires; a refused entry restores the previous tab. Leaving Market or casting off closes Trade without continually closing manual Trade at sea.

## Integration boundary with #64

Native `Flight.cs` uses `Panel.HelmInput` for the E/Q decision. The existing web guest `Lift` handler still reads the old snapshot directly. Without changing any bridge file, `run.py paired` compiles this one guest-only condition in a transient KeyParity source copy, keeping the host/local branch intact:

```diff
-if(game.Self?.room==Room.Helm){
+if(game.Hosting?game.Self?.room==Room.Helm:panel.HelmInput){
```

This is the only extra binding required in the composition test. It consumes #64's existing E-down edge; no JS, movement handover, socket or local burst fix is included here.

## Reproduce from the project root

```sh
python -B Tests/SeatIntent/run.py base --reuse
python -B Tests/SeatIntent/run.py candidate --reuse
python -B Tests/SeatIntent/run.py paired --reuse
python -B Tests/SeatIntent/run.py repeat --reuse
python -B Tests/SeatIntent/verify.py
```

`--reuse` checks the frozen source hashes. `base --refresh` instead recaptures current inputs and can require rebasing the diff. Each variant starts fresh. The direct runner uses the local .NET 8 compiler (C# 9, warnings as errors), real in-memory host and guest sessions and delayed serialized packets. KeyParity runs the local managed client harness and JS replay, not Unity, a live player or an external service. Base and candidate use the original KeyParity entrypoint and assertions. `paired` and `repeat` inject only the above binding in the compiler and rerun the same assertions. Use `--suite direct`, `--suite session` or `--suite parity` to run one suite.

**Expected scope:** base exits 1. Candidate passes all direct and native cases but exits 1 on the unadapted web hatch comparison. Paired and repeat require all guest checks and no new failures; the full upstream suite still reports the two existing non-guest failures `restricted.exiled` and `restricted.medbay`. See `Evidence/SeatIntent/summary.json` for verified counts and hashes and `*-parity.json` for exact native and web edge data.
