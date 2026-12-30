# 115 · Keel EVA: A left, D right

[Before/after crops](KeelMove.png) · [Patch](../../Tests/KeelMove/candidate.patch) · [Reproduce](../../Tests/KeelMove/README.md)

**On screen:** the camera follows the hand. Under the keel, A used to carry the player right relative to the hull, and D left. With the patch A approaches a screen-left leak and D approaches a screen-right one. W still goes toward the bow (up), S toward the stern (down).

| 05 Silk Knife · 400 ms hold, then release | Arrival | Before | After | E after fix |
|---|---:|---:|---:|---|
| A, left leak | [165 px](screens/before-left-entry.jpg) | [289 px](screens/before-left-walk.jpg) | [41 px](screens/after-left-walk.jpg) | [Deploying](screens/after-left-use.jpg) |
| D, right leak | [165 px](screens/before-right-entry.jpg) | [289 px](screens/before-right-walk.jpg) | [41 px](screens/after-right-walk.jpg) | [Deploying](screens/after-right-use.jpg) |

Horizontal gaps use the centre of the orange repair pin, not the floating label, relative to screen centre. These are paired offline Chromium captures of the unedited **Stage-Q Flight bundle**, High, 1366×768, with recorded `Bridge.Frame` output from two controlled `World.Hit` scenarios. The same 2.4 m walk left 5.6 m before versus 0.8 m after; E went from unavailable to claiming the actual leak. [Frames and input](visual.json). No live server or native Unity launch.

**Cause and fix:** both walking cameras invert up, not forward, beneath the hull. The old controllers sent the same signed X to every station. `GameSession.ShipAxes` uses the authoritative hand at dispatch for both local and remote orders. It copies only lateral `move` orders in `Room.Underbelly` and flips X once. It preserves station checks, release, Y/Z, raw `World.Act` ship coordinates and caller-owned orders. No camera, orbit, wind, simulation, AI or protocol change. The parent owns application; production was not edited.

- [Before](before.json) → [candidate](after.json): 50 failures → 0 in 237 checks / 32 cases. No cross-client world differences. All four designs, diagonals, held A/D into and out of EVA, guest inputs before and after acknowledgement, boarding from the keel, denied 6 aboard, return, pause, Q, arrow trim through lance launch, R approach and interruption. At 200 ms, patched A moved −63.5 px relative to deck origin in Flight and −75.9 px in the managed OrbitalStage camera projection; D the opposite.
- [Stock KeyParity](parity-base.json) / [patched KeyParity](parity.json): 604 checks passed each. Only the `repair.breach` trace changed: the A cancellation tick reversed X as intended.
- [Boundary](boundary.json): 12 checks per side including all eight AuthorityShift cases. Bots approached ±2.20 m, claimed at tick 16, installed at 106 and restored the hull identically.

**Parent:** from the project root `git apply --no-index --check Tests/KeelMove/candidate.patch` then `git apply --no-index Tests/KeelMove/candidate.patch`. Recheck current sources with `python -B Tests/KeelMove/run.py`. Do not add a second flip in either client. The historical RepairSight replay uses the old workaround keys; swap its manual A/D on the keel only if recapturing it.
