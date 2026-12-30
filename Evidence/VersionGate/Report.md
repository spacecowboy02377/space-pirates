# 102 · Protocol 4 admission

**VersionGate and strict CrossPlay: PASS.** `before/results.json` and `before/admission.log` reproduce the original failure: a v4 Welcome alone let the Flight-03 guest change the host roster, reserve a berth or create a second hull. `CrossPlay/results.json` records the final ephemeral-loopback matrix against the pinned Flight-03 managed assembly.

| Guest → host | Result |
|---|---|
| 04 → 04 and 03 → 03 | Crew and own-ship admission, disconnect, same-ID and same-hull resume with rotated ticket. |
| 03 → 04 | Missing Hello version denied before identity assignment, resume lookup, berth selection or launch. No Welcome, snapshot, reservation or additional hull. |
| 04 → 03 | Client rejects the incompatible Welcome, warns and closes automatically. The old host had already assigned a seat; an own-ship request left an AI hull. Match builds before joining. |

`VersionGate.log` covers explicit wrong versions, malformed or absent Hello, unseated orders and voice, caller-owned settings, retries and protocol-failed attempts to use a valid ticket. The v4 host still accepts the original ticket afterward. The version check is an application compatibility check, not a substitute for the crew code.

**Contracts:** `contracts.json` records a stable source capture matching the matrix. Session, SeatIntent (52/52), StationRace (12/12), AuthorityShift, HandoverFix, Flotilla, ResumeSteering, Direct, RadioWatch and 13 selected Wire cases passed. Flotilla exercised 15 remote clients and six resumes, with zero missing snapshots, commands or eligible voice deliveries. No native player or live voice device. See `Tests/VersionGate/README.md` for staging and reproduction.

**Separate test maintenance:** `contracts.py` exits 1 for MountLock. Its three failures reproduced byte-for-byte with the SHA-verified pre-gate GameSession and Codec (`before/MountLock.log` vs `MountLock-current.log`). `Tests/MountLock/Lifecycle.cs` issues station actions before the guest observes respawn, a refused action on the prior station, or prize reassignment. `MountLock-snapshot.diff` inserts `m.Sync()` at lines 51, 70 and 105. A private copy passed every case with no changed assertions (`MountLock-snapshot.log`, `before/mount_compare.py`). No MountLock source was edited.
