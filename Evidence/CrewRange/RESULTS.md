# CrewRange · Matrix01 · PASS 40/40

Designs **02, 05, 10, 24** each passed every row. Each row describes one run per design; the support ship is excluded. Unpaced C# `Direct` sessions, one process, real ephemeral `127.0.0.1` TCP. No frontend or people-count inference.

| Crew | Captain | Officers | Deckhands | Guest shots / helm denials | Target hull left |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 3 | 1 | 2 | 0 | 2 / 2 | 82 |
| 4 | 1 | 2 | 1 | 3 / 3 | 73 |
| 5 | 1 | 2 | 2 | 4 / 4 | 64 |
| 6 | 1 | 2 | 3 | 5 / 5 | 55 |
| 7 | 1 | 2 | 4 | 6 / 6 | 46 |
| 8 | 1 | 2 | 5 | 7 / 7 | 37 |
| 9 | 1 | 2 | 6 | 8 / 8 | 28 |
| 10 | 1 | 2 | 7 | 9 / 9 | 19 |
| 11 | 1 | 2 | 8 | 10 / 10 | 10 |
| 12 | 1 | 2 | 9 | 11 / 11 | 1 |

- Captain (rank 2): **240 HP**; officer (rank 1): **160 HP**; deckhand (rank 0): **120 HP**. Captain:officer **3:2**, captain:deckhand **2:1**, officer:deckhand **4:3**. A three-seat crew has no deckhand.
- 1,180 TCP commands. Test ship #36 was launched by guest hand 4; its crew joined that ID, not host ship #1. Only its captain could take the empty helm and steer. All 260 noncaptain seats fired and received `Only the captain steers`; all 40 unauthorized brakes failed. The target lost steering below 18 hull, not the firing ship.
- 40 officer returns: same hand and ship, new peer and ticket, cabin then battery slot 1. All consumed tickets rejected. At each 12-seat start a newcomer could not take the held berth. After testing N, each test ship filled to or stayed at 12 and refused a 13th seat with no identity or frame.
- Six negative controls failed as required; no game defect found in this matrix. SDK 8.0.408, runtime 8.0.21, protocol 4, clean Release build. `Matrix01/inputs.sha256` identifies the 30 shared files, unchanged through the run. `Matrix01/index.json` records build/child exits, checksums and controls; `Matrix01/cases.jsonl` holds the observations.

From `D:/space pirates`: `python -B Tests/CrewRange/run.py Matrix01 --verify`. To repeat, use `python -B Tests/CrewRange/run.py Matrix02` with an unused label.

Provenance: `frozen.sha256` is the earlier intake snapshot, not the tested manifest. Ignore `Current/`: its drift guard failed when `Session/Instruments.cs` changed during execution. Matrix01 was built afresh.
