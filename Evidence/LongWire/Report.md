# 34 · LongWire — private voyage under jitter

**The authority held. The visible risks are a hard snap on resumption and misleading gun readiness.** All 44,102 delivered world snapshots matched the host’s public state at send time, and all 150 pairs converged after draining the queues. [Tables](Metrics.md) · [Per-run evidence](results.json) · [60 Hz release trace](recovery-seed34.csv).

| Nominal RTT | Shot → visible confirmation p95 | Position error p95, Unity / Flight model | Repair press → visible seal, worst |
|---:|---:|---:|---:|
| 0 ms | 100 ms | 4.67 / 1.73 m | 18.45 s |
| 60 ms | 167 ms | 7.18 / 3.75 m | 18.60 s |
| 140 ms | 233 ms | 9.87 / 6.26 m | 18.65 s |
| 300 ms | 417 ms | 14.79 / 11.27 m | 18.85 s |

No hold in this table. Per-shot p95 is pooled; position is the worst seed’s p95. These are simulation and display-sampling results, not measured video, GPU, audio or socket latency.

## Reproduce

From `D:/space pirates` with Python and the installed .NET 8 SDK:

```text
python -B Tests/LongWire/run.py
python -B Tests/LongWire/run.py --repro
```

The first command regenerates the tables, JSON and CSV. It exits 0 on the gameplay, authority and recovery contracts. The second is an isolated **known-red** readiness check: exit 1 with `frame=60 delay=0 rounds=69 notice='Reloading'` on the tested build, 0 when cleared. Build or harness errors are distinct. Build, NuGet and temp paths are per-run disposable directories under this evidence folder; package sources are cleared. No saves, sockets, voice, Unity process or production changes.

## Findings and concrete changes to consider

1. **One-frame correction.** In the crew run sail at full throttle, hold deliveries in both directions during `[6,7)` s, then release the ordered backlog. At 300 ms, seed 34, the peer advanced from tick 174 to 204 on one display sample while the host reached 210. The Unity position model moved **55.143 m** in that sample; Flight moved **17.652 m**. All delayed seeds crossed Unity’s snap gate. See CSV rows at 6983.333 and 7000 ms. `Client/OrbitalStage.cs:61–64` switches to alpha 1 above 2600 m²; `Playtest/src/ships.js:70–78` uses a 62 m cutoff and capped lead. A **test-only alternative** detects the first fresh sample after ≥300 ms without progress and limits motion toward the normal Unity pose to 120 m/s until caught up. It reduced the release step to **2 m**, but took up to **850 ms** to regain the uninterrupted track. Do not substitute that delayed pose for targeting. Prefer a short, explicit stale-link/reacquisition cue and a bounded camera correction for the same hull; retain cuts for real vessel changes. Evaluate the tradeoff visually before adopting the cap.

2. **Ready → refused → stale Reloading.** In the rival run take the facing battery, select Repeater and press Space at 2.150 and 2.350 s. At 140 and 300 ms all eight seeds per profile still showed zero cooldown on retry; the host correctly refused the second shot. After cooldown ended, `GameSession.Notice` still said `Reloading`. The short repro removes jitter: select at 0.1 s, trigger at 0.5 and 0.7 s, inspect at 2 s. `Session/Explain.cs:34` supplies the refusal, while `Session/GameSession.cs:120–132` clears only dock/field cases. Flight’s readiness uses `hand.delay` independently of its 3.2 s toast (`Playtest/src/hud.js:23–28,45–46`); Unity’s toast lasts 3.5 s (`Client/Flight.cs:150,190`). Show **pending** after a remote trigger, resolving on the shooter’s new launch signal or refusal, never spending ammo optimistically. Clear only a still-current reload refusal on an authoritative positive→zero cooldown transition for that hand; preserve unrelated notices. Re-run `--repro` and the full matrix.

3. **Late confirmation is not a missing shot.** Hold the 6.400 s trigger from 6 to 7 s: the host accepts it once on release and confirmation takes 600–783 ms. Instead hold the response at 6.500 s (6.600 s at 300 ms RTT) for 1 s: launch and impact become visible together after 1100–1200 ms. The live bolt is gone; the retained launch signal is 25–33 ticks old. Both clients ignore sounds older than 12 ticks (`Client/Soundings.cs:134`, `Playtest/src/audio.js:127`). Use a compact late-result indicator keyed to the shooter’s signal ID, not replayed projectiles or audio. Fresh shots 5–8 matched the no-hold run exactly. Post-hold lookout control also matched, within 383.333 ms of the request in the worst run.

**Repair and control:** A real cannon hit opened the opposing captain’s hull. With repair watch on standby, selecting the wound on H sent room + patch. Each of 100 repairs routed, deployed for 90 ticks and ran autonomously for 450 ticks; returning to a gun did not cancel it. The leak closed, plating stayed at 76% and air was not refunded. A `[17.5,18.5)` s delivery hold spanning handoff delayed the hands-free display by 333–500 ms from host handoff; seal time was unchanged against the matched trial. `Instruments.View()` progress tracked the delivered frame and never regressed within a stage. Officers never gained helm control before or during a hold. Eight shots per duel spent eight rounds, three intercepted and five hitting. The denied retry spent none.

## What ran

- [Harness](../../Tests/LongWire/Program.cs): two real `GameSession` instances per trial, production `Instruments`, `World`, `Codec`, `Request`/`Send`/`Receive` and host `Tick`. No injected damage, teleports, edited inventories, bot orders or forged packets. A crew officer sails with the host in Free sail; a second scenario launches a rival player ship. The host uses throttle, rudder, climb, brake, lookout interception and return fire. See [motion](../../Tests/LongWire/Motion.cs) and [duel](../../Tests/LongWire/Battle.cs).
- [Clock and delivery](../../Tests/LongWire/Link.cs): integer thirds of a millisecond. Independent seeded triangular jitter per direction about RTT/2, bounded at ±12/24/50 ms; FIFO clamps overtakes. Seeds 34, 73, 101, 127, 251, 503, 757, 997; one deterministic zero-delay reference. Each profile has clean and held sail runs plus clean, trigger-held, ACK-held and repair-held duels. A hold queues packets due within a one-second interval and releases them together. No packet loss or disconnect/rejoin. Host time keeps advancing. Due packets precede a coincident 30 Hz tick, followed by player actions and a 60 Hz observation. Only the latest state at that observation is considered visible. No actual render, polling or bridge overhead.
- The host emits 10 Hz deflated snapshots plus the welcome snapshot. Each received peer world is compared to `Codec.Print(host.State)` captured at **send**, not the newer host at receipt. Private input axes and leases stay absent. Every host sailing position is compared to the zero-delay trajectory, with held runs compared to their clean counterparts. Time-dependent air expenditure need not match across delays.
- There is **no positive ACK packet**. A confirmation requires the correct new shooter signal, matching ammo debit and cooldown in the first matching frame. Wire ACK is arrival of that frame; visible ACK is the next display sample with the signal and debit. Shot effects, warnings and interpolation must not be inferred from intermediate packets drained in a burst.
- `GameSession` replaces state rather than interpolating it. The translation-only models apply the source formulas at 60 Hz to the peer vessel: Unity gain 22; Flight local gain 26 plus velocity lead up to 90 ms from last snapshot arrival. Distance is to the latest 30 Hz host position. Camera, rotation, browser scheduling, UI refresh throttles and HUD pixels were not tested. `Client/` and `Session/` references are relative to `Unity/Assets/Scripts/`.
