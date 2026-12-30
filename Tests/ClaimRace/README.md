# Claim race — offline regression tests

From the project root with Git Bash and the installed .NET 8 SDK:

```sh
bash Tests/ClaimRace/run.sh
bash Tests/ClaimRace/run.sh Approach PayoutEnter     # paired depletion control + timing sweep
bash Tests/ClaimRace/run.sh Shipmate Approach Controls # independent working controls
```

Or `cd Tests/ClaimRace` first (to select the local SDK), then `dotnet build -c Release --disable-build-servers -m:1` and `dotnet bin/Release/net8.0/ClaimRace.dll`. Restore sources are local only. The script also keeps CLI state and build temp files in `obj/`.

Arguments are exact case names: `ThreeWay Release StaleLock EmptyLock Shipmate Approach PayoutEnter Controls`. Exit 0 = all selected checks pass; 1 = regression(s); 2 = unknown case. These are strict behavior tests, not a baseline that treats a known failure as success. The build links the current simulation and session files, omitting the direct transport. No game client, socket, save, patched clock or authoritative state seeding is needed. Captains use real input, their respective `Instruments.View()` and the game's own synchronized snapshots. Roles A/B/C are host/guest/guest except that Shipmate puts C on A's ship.

`Approach` and `PayoutEnter` vary only the timing of Enter. The latter tests a lock already shown as recharging, **not** normal disengage while travelling to a valid destination. Enter need not brake an ordinary manual handoff. `Controls` tests that distinction and C. The runner logs observations; the captured report is in `Evidence/ClaimRace/`.
