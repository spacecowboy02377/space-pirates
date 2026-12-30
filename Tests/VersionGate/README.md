# Protocol 4 admission

From the game root, with the installed .NET 8 SDK:

```sh
python -B Tests/VersionGate/run.py --matrix
python -B Tests/VersionGate/contracts.py
```

The first command checks the shared session in memory, then runs `Tests/CrossPlay` against the checksum-pinned Flight-03 managed assembly on ephemeral IPv4 loopback. Omit `--matrix` for the in-memory test alone. Neither command launches a game, opens a player save, starts Unity or uses an audio device. Logs and isolated intermediates are under `Evidence/VersionGate`; temporary build trees are removed on exit.

`Program.cs` sends raw missing, invalid and mismatched Hello bodies, including attempts to use a real reserved ticket. It checks the denial packet, world, identity allocation and successful subsequent v4 resume, including ticket rotation. `GameSession.Request` stamps a copy of caller options; do not initialize `Passage.protocol` to the current version or a missing JSON field can be accepted. The v4 client rejects incompatible Welcomes before importing a ticket, snapshot or voice. Flight-03 hosts cannot precheck and may already have launched a ship; use the same build on both ends.

`contracts.py` stages existing Session, SeatIntent direct, MountLock, AuthorityShift, HandoverFix, Flotilla, RadioWatch, StationRace, Direct and Wire tests from current sources. It uses the Session C# 9 project settings for SeatIntent. Flotilla and HandoverFix install their own loopback-only listeners. For Direct and Wire only, the temporary copy of `Wire.Listen` binds IPv4 loopback instead of a wildcard. Wire's dual-stack `BadSettings` case is excluded. The runner checks all exits and records input hashes and any changes during the run in `contracts.json`; it does not suppress unrelated failures or apply test fixes.
