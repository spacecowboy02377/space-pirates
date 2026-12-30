# CrewRange · Direct TCP matrix

From `D:/space pirates` (Git Bash), choose a **new** run name. Verification alone makes no writes or connections.

```sh
python -B Tests/CrewRange/run.py Matrix02
python -B Tests/CrewRange/run.py Matrix02 --verify
sha256sum -c Evidence/CrewRange/Matrix02/inputs.sha256
```

`run.py` freezes SHA-256 for all shared C# files, the harness and Armada inputs. It copies them under the new evidence directory, adds `CrewRange.cs` as the entry point beside an unchanged `Tests/Armada` project and builds there with Armada's offline NuGet config, .NET 8 pin and private caches. It deletes that temporary tree and rejects input drift or incomplete receipts. The compiled shared subset is Armada's: Simulation, Session/{Codec,Direct,Explain,GameSession}, Network/{Wire,VoicePacket}. No device, save, Unity or frontend runs. Only the harness binds a TCP listener, via Armada's `127.0.0.1:0` seam. One process, unpaced ticks, scripted sessions; this is not a rendering, WAN, performance or user-count test.

- The support ship has the host and two `join=-1` Direct officers. A Direct captain launches the test ship with `join=0`; each other guest enlists by that hull's positive ID. At exactly N **all N aboard it** are independent Direct + GameSession seats. No initial hires count. Public worlds are compared across the two crews. `seated` tuples are `[hand ID, initial Wire peer, rank, HP]` in admission order.
- One rank 2 captain (240), two rank 1 officers (160 each), N−3 rank 0 deckhands (120 each). Captain:officer = 3:2, captain:deckhand = 2:1, officer:deckhand = 4:3. No deckhands at N=3. Every noncaptain tries an empty helm. Require actual `Denied` and unchanged station, then captain steering and braking, with an intervening rejected noncaptain brake.
- Disconnect one officer from battery slot 1. Check the reserved relief and its exclusive deadline (departure tick + 2701), refusal to fill that hold at 12, and return on a new wire as the same hand with rotated ticket. A consumed ticket cannot sign on elsewhere. A berth is not a station: the officer returns in the cabin and explicitly retakes slot 1.
- Every noncaptain mans and fires a facing repeater, rotating after reload. `guns` is `[hand ID, zero-based battery slot, bolt ID]`. Check bolt owner/target, attribution, readiness, magazine, replicated shots and target damage. A disabled support ship correctly loses steering below 18 hull; the test ship must still sail. Only after N is exercised do smaller rosters expand to 12; another authenticated peer must receive the ship-full reason, no seat or frame, and no change to public state.
- Six `RED` exits are required **before** the matrix: leave a bot, reverse the expected signing order, request deck instead of helm, omit the return ticket, fire from the wrong side and ask for overflow with one berth still free. Each must trip its own assertion. `index.json` records these, the SDK, source/build/receipt digests and exits. `cases.jsonl` has one row per design/size. Exit 0 requires a complete, independently rechecked matrix against current inputs.
