# OpenWorld — offline gameplay regression probe

From `D:/space pirates` with Python and an installed .NET 8 SDK:

```text
python -B Tests/OpenWorld/run.py raid
python -B Tests/OpenWorld/run.py
python -B Tests/OpenWorld/run.py replay
```

`raid` is the shortest Raid reproduction. `free` isolates the empty-map job offer. `fleet` gives all prizes AI captains, `cap` exercises human rescue, launch pressure and recovery, `ore` runs an active multi-hour crew economy, `gold` exhausts all gold simultaneously, and `ai` runs the two seeded destruction controls. No scenario argument runs the entire audit. **Exit 1 is an observed availability failure**, 0 means the selected checks passed, and 2 means an invalid scenario setup or replay discrepancy. Build failures are separate, with no `END` marker. The `replay` command checks the saved trace, not whether the historical behavior is desirable; a changed game may legitimately diverge.

`python -B Tests/OpenWorld/run.py --save` replaces the generated evidence only after a completed audit and exact replay using the same assembly. `Evidence/OpenWorld/Findings.md` describes the recorded revision; revisit it if refreshing evidence. `sha256sum -c Evidence/OpenWorld/sources.sha256` checks which shared sources still match. The runner uses a disposable directory under this test for compilation, CLI home, caches and temp files, no package feeds, no build server, one logical processor as seen by .NET, and a 128 MiB managed heap limit. It links C# 9 rules and session sources but excludes the socket transport. No installation or game build is required.

## Reproducing the capture sequence

Choose Raid, Keelwing 02, six hands. Set course for Silk Knife and fire the storm lance at its drive. Board when disabled, target its captain with your sidearm, and claim the bounty. Pursue Shearwater then Secondhand Ghost; aim at the hull with two close lance shots a recharge apart, board and claim. Reboard if necessary. Return to Anchorage, dock, go to the right stall and sign **Take a prize**. Cast off and cycle targets; return to the factor to try both ore jobs. For exact timings use `orders.tsv`, scenario `raid`, starting from frame zero. `fleet` repeats this with appointment and release immediately after taking the last hull.

The simulation has no world-seed argument. Fleet, clock and command traces are deterministic; only the extra caretaker designs/crew sizes use a seeded `Random` (2606/2612). No test changes positions, damage, clock, ownership, inventory, AI behavior or contracts directly. `orders.tsv` columns are scenario, frame **before** the operation, actor, kind, JSON, accepted. `begin` uses a `Passage`; `join` and `leave` identify the transport peer, `input` uses the assigned player ID and an `Order`. Same-frame rows execute in file order. The `end` payload is the SHA-256 of UTF-8 `Codec.Print(world)`; no reconnect keys or saves are captured. Local readout navigation (opening Trade or cycling T) is not a simulation order.

The audit uses `GameSession.Begin`, in-memory `Request/Receive`, `Disconnect`, `Input`, and public `World.Act` for the other player identities. `GameSession.Tick` advances the world except for the long, stable, no-vacancy delivery block which calls `World.Step` at the same 30 Hz. The independent replay advances **every** frame via `GameSession.Tick` and submits peer orders via client `Input` and host `Receive`. Handshake snapshots are decoded; subsequent broadcast frames are discarded rather than stored. Chart rivals exclude allied, lost and docked ships, just as the T key does. The separate AI control samples the stricter `World.Enemy` once per second; that is not a guarantee of line of sight or range.
