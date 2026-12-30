# ThreeFlags — Docking

**Fixture error, not a rejected dock.** The current sources reproduced 12/13 before the test change (`#1 dock(0,0,0) denied:` with an empty reason). The corrected suite passed 13/13, exit 0, including Allegiance and BountyAllegiance. See [Suite.txt](Suite.txt). No game code changed.

## What happened at frame 1035

- The parties boarded at frame 15. Repair ended at 645. The 32 s combat countdown reached zero at 976, well before the attempts at 1035. At that point Grey was 89.1 m from Anchorage and Blue 80.4 m, both within 99 m. There was **no settlement** in this scenario.
- Grey was refused for two boarders; Blue was refused for an away hand. Blue's return through Stations let Blue dock immediately. Grey was still refused with Red aboard. After Red returned through Stations, Grey docked immediately, still at frame 1035. Red never docked. [Frame1035.txt](Frame1035.txt) is the instrumented original sequence.
- `GameSession.Input` returns the host's authoritative outcome. On a successful retry, `Warn("")` clears the refusal, advancing `NoticeId` from 2 to 3. The old test treated that as failure despite `Input=true` and `G.docked=true`. A peer's `Input=true` means sent, not accepted; this fixture's in-memory wire delivers refusals synchronously, then confirms service on the next snapshot (1038).
- The helper now distinguishes host and peer and requires a fresh, nonempty refusal for every expected denial. Docking checks the helms, cabins, range, expiry, refusal reasons, ship state, same-frame releases and both notice clears. [Controls.txt](Controls.txt) shows four deliberately incorrect fixture variants rejected without changing gameplay.

## Independent combat-lock control

[Release.cs](release-probe/Release.cs) uses the same Battle setup with a partially spent boarding lock. At frame 105 both `accept` and `execute` separately renewed the winner's lock from 29.000046 s to 32 s. Each refused docking with no boarders at ticks 959 and 960. Repeated single-precision subtraction left 0.00014360994 s at tick 960; both docked at the first zero, tick 961 (frame 1066). This does not account for the original frame-1035 failure. See [Settlement.txt](Settlement.txt).

From `D:/space pirates`, using installed .NET and existing offline reference packages:

```sh
dotnet run --project Tests/ThreeFlags -c Release --artifacts-path 'D:/space pirates/Evidence/ThreeFlags/Docking/build' -p:UseSharedCompilation=false
dotnet run --project Evidence/ThreeFlags/Docking/release-probe -c Release --artifacts-path 'D:/space pirates/Evidence/ThreeFlags/Docking/release-build' -p:UseSharedCompilation=false
```
