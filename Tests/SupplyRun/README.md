# SupplyRun — private PvP shipment replay

Run from `D:/space pirates` with Python and the installed .NET 8 SDK. No server, sockets, renderer, save slots, NuGet feeds or game assets. Run the wrapper, **not** the project directly; it copies the shared C# inputs into a disposable directory first.

```sh
python -B Tests/SupplyRun/run.py fast-port paced-port harbour-port
python -B Tests/SupplyRun/run.py harbour-retreat host-retreat
python -B Tests/SupplyRun/run.py --itemise
python -B Tests/SupplyRun/run.py --candidate --itemise
```

`--proof NAME` writes the build and replay transcript, input and compiled-source hashes and, if requested, the private diffs into a **new** `Evidence/SupplyRun/NAME/`. Existing run names are refused. No proof name means console only. Omit `--candidate` for the current shared rules, including after integration. The candidate is source-specific and intentionally rejects already-applied edits. Omit `--itemise` to ignore the optional salvage breakdown and, in candidate mode, leave its extra edit out of the build.

## What is exercised

- Six separate player identities, two crews with deliberately repeated names. Ordinary `GameSession.Begin` plays the first captain with five guests. `BeginHarbour(false)` has no player and waits for the first launch; all six are guests. Every guest goes through `Request`, `Send`, `Receive`, serialized commands, denials, and full compressed 10 Hz snapshots. Only the host ticks at 30 Hz. This is in-process traffic, not a socket, public match, or rendered client test.
- Shared `Instruments` drives the controls and supplies the Trade and Voyage log rows. Walking to the factor uses normal movement input. No test seeds cargo, progress, crews' wallets, hits, positions, node clocks, combat timers or ship states. All travel, cuts and weapon impacts come from gameplay. No prebuilt world, AI opponents, restart saves or synthetic settlement events.
- Eight bounded voyages; at most 15,500 ticks per voyage. Receipt failures detected after payout are checked after the terminal wallet audit, so `FINAL` lines survive the presentation regressions. Only the two crews' signed work and cargo enter the expected balance. New work starts at zero, a same-crew overlap retains elapsed time without multiplying extraction, and one personal job pays once even after multiple matching cuts.
- `fast-port`: a guest relaunches and the local captain docks before the next guest broadcast. `paced-port` changes only the interval before docking. `harbour-port` delivers every packet but coalesces one mate's two consecutive HUD paints. Other seats are controls.
- `harbour-bounty`, `host-accept`, `harbour-split`: matching mixed holds with different outcomes. Full boarding pays the first prize; only the bounty choice adds its 45 cr. A split floors cargo (including first credit) and gold separately; it does not fulfil a prize job. A second opposed claim cannot pay twice. Rescued or relaunched hands keep completed personal work, sell no stolen ore, and see zero deliveries. Accepted sailors join the actual sale in berth order, without inheriting past captures in their logs.
- `harbour-retreat` and `host-retreat`: exchange the local/remote challenger. A lance drives a loaded miner off an unfinished second cut. The challenger receives a real denial, then starts the same seam after release. Its crew must complete all 300 ticks. A different hand's later refusal must not be cleared by that retry.
- Every voyage tests the inside-port combat denial and final blocked tick, unlock, service, per-hand balances/contract status, identical wallets on all peers, empty holds, final crews, inactive cutters, no pending projectiles and empty redocks. `--itemise` also checks an at-sea salvage receipt and a second observer whose view combines the salvage and sale. That observer must not infer an unsupported breakdown.

Latest paired evidence: [comparison and candidate guidance](../../Evidence/SupplyRun/RESULTS.md).
