# Design transfer: no live solo loss reproduced; same-design overwrite requires a private/solo mix

**6 checks passed; 12 child-process interruptions per run.** The ordinary run exited 0. The optional `--require-origin` policy probe exited 2 for 2 conditional overwrites with zero scenario failures. The two runs produced identical scenario output. No production edits, game server, real save directory, editor, browser, direct transport or synthetic ship, damage, wallet or rank mutations. Real `GameSession.Input` orders and ticks; local peers exchange protocol packets through `Send`/`Receive` delegates. The test removes its own GUID subdirectories under `Evidence/DesignTransfer`; no Captain files remained.

## Actual solo behavior

- `Tests/DesignTransfer/Program.cs:77-111`: in separate child processes for 02, 05, 10 and 24, exit without a final save or `Dispose` (a) after paying for real hull and personal upgrades and signing at port, (b) after mining iron and advancing a contract without docking, (c) after a fresh start **before** its first dock. Reopen with a new slot and session; compare the exact paid outfit, credit balance, tank and contract, plus both files of every previously recorded design. No swap or rollback of paid items. Only unbanked ore and in-flight progress disappeared. This is interruption **after** a completed save, not power loss during a write. Fresh start is an API control, not evidence of a UI reset.
- `Program.cs:112-146`: a solo 02 captain boarded and captured the AI 05. Self-appointment was rejected; a living officer took the 05. The player kept the 02 and banked the 160 cargo on return. In a separate raid the AI caused suffocation; `relaunch` changed hull ID, not design, rank-dependent command or paid equipment. Reopening after docking worked in both runs; the other design's files were unchanged.
- `README.md:23`, `Docs/Field-guide.md:11,40`: solo banking is per design at port; private economy is transient. `Playtest/Host/Bridge.cs:67-79` and `Unity/Assets/Scripts/Client/Flight.cs:53-65` open a slot only for solo. `Simulation/Watch.cs:23-36,126-172` preserves fittings on wreck relaunch; bot skippers can yield but do not issue boarding, acceptance, bounty or appointment orders. `Simulation/Prize.cs:51-56` bars a captain from appointing themselves. Thus the following player transfers need another acting captain and are **not** normal solo paths. Client gating was inspected, not executed.

## Real transfers, deliberately attaching a solo slot where the clients do not

`Program.cs:150-223`: a private 10 skipper bought plating (110) and a suit (85), signed contract 2 and banked 55 credits in an isolated test slot. Host 02 used a real drive lance, boarding, surrender and settlement. The test checks the original plate stays on the prize. It explicitly calls `SaveAtPort` with the transferred hand at port, then reopens the original design. No match order wrote to disk by itself.

| Sequence | On board | Forced persistence result |
|---|---|---|
| Bounty → rescue → port | New stock 10; 55 credits, suit, contract 2. Old 10 still has its plate. | **True**; reloaded 10 had zero plates and no refund. |
| Bounty → rescue → boarded again → accepted as deckhand → appointed to 05 → released → port → buy cutlass | Original hand became captain of 05, retained suit and contract, received a share and paid for a cutlass; 75 credits left. | **False** for 10 slot, including direct `Commit` of 05. Both 10 and independently paid 05 primaries and backups stayed byte-identical. The new private purchase is not solo progress. |
| Accepted → appointed to a different, unfitted 10 → port → buy cutlass | Original fitted 10 remained a separate prize. New 10 had suit, cutlass, 25 credits and no plate. | **True**; reloaded 10 incorporated the new hand state and dropped the old plate. |

`Simulation/Prize.cs:110-125,158-188` gives a fresh rescue hull with the same design, unlike `Watch.Recommission`; `Session/Instruments.cs:181,183` describes these separately. Hull fittings stay on the captured hull; personal gear, wallet and contract stay with the hand. That is not a save bug. The **conditional persistence hazard** is `Session/SoloSlot.cs:79-89` checking present membership and design but not original hull lineage; `Session/Codec.cs:19-24` copies that current hull wholesale. A different *design* fails closed. A different *hull of the same design* passes. The prior primary may remain as the rotated backup; this test establishes replacement of the active record, not permanent destruction of both copies.

**Recommendation:** no production change for the current rules. Keep private matches detached from solo saves. If player transfers become possible in solo, pause banking and flag purchases as unbanked on transfer until a deliberate progression policy exists. Bind eligibility to original command lineage, preserving it across ordinary `Recommission` but not `Rescue` or prize appointments. Design or rank alone cannot distinguish these cases; raw hull ID alone would reject legitimate wreck relaunches. Do not auto-open the destination design or clone the prize's fittings.

## Reproduce from the project root (Git Bash, offline)

The default SDK 10 requested unavailable .NET 8 reference packages from the restricted local source. Using the installed 8.0.408 SDK directly resolved the build with zero warnings/errors and no downloads. Artifacts are private to this probe.

```bash
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_HOME="D:/space pirates/Evidence/DesignTransfer/cli" NUGET_PACKAGES="D:/space pirates/Evidence/DesignTransfer/packages" MSBUILDDISABLENODEREUSE=1
dotnet "C:/Program Files/dotnet/sdk/8.0.408/MSBuild.dll" Tests/DesignTransfer/DesignTransfer.csproj -restore -nologo -p:Configuration=Release -p:ArtifactsPath="D:/space pirates/Evidence/DesignTransfer/artifacts" -nr:false -v:minimal
dotnet Evidence/DesignTransfer/artifacts/bin/DesignTransfer/release/DesignTransfer.dll
dotnet Evidence/DesignTransfer/artifacts/bin/DesignTransfer/release/DesignTransfer.dll --require-origin
```

Exit 1 = a scenario assertion failed; exit 2 = only the optional policy check detected an origin overwrite. Shared .NET branch only; no claim about Unity runtime or bridge dispatch timing.

## Run output (same for both modes)

```text
banked {"credits":55,"kit":1,"blade":0,"gun":0,"design":2,"plates":1,"rig":0,"level":0,"contract":1,"crawl":false}
  banked {"credits":15,"kit":0,"blade":1,"gun":0,"design":5,"plates":0,"rig":1,"level":0,"contract":1,"crawl":false}
  banked {"credits":20,"kit":0,"blade":0,"gun":1,"design":10,"plates":1,"rig":0,"level":0,"contract":1,"crawl":false}
  banked {"credits":10,"kit":1,"blade":0,"gun":0,"design":24,"plates":0,"rig":0,"level":0,"contract":1,"crawl":true}
  child exit without Dispose: paid, all 4 designs reopened; primary + backup stable
  child exit without Dispose: ore, all 4 designs reopened; primary + backup stable
  child exit without Dispose: fresh, all 4 designs reopened; primary + backup stable
PASS solo / abrupt exit
  flagship 02 retained, officer commands 05; prize cargo=160
PASS solo / captured AI and appointed officer
  Suffocated: hull #1 -> #83, design 02
PASS solo / AI wreck and relaunch
  rescue #34 -> #53, design 10, plates original/new=1/0
  forced slot 10 on #53, SaveAtPort=True; paid={"credits":55,"kit":1,"blade":0,"gun":0,"design":10,"plates":1,"rig":0,"level":0,"contract":2,"crawl":false}; now={"credits":55,"kit":1,"blade":0,"gun":0,"design":10,"plates":0,"rig":0,"level":0,"contract":2,"crawl":false}
  CONDITIONAL: attaching solo storage to private play replaced the paid plate on disk; original still fitted in-world
PASS private probe / executed, rescued, docked
  rescue #34 -> #65, design 10, plates original/new=1/0
  forced slot 10 on #41, SaveAtPort=False; paid={"credits":55,"kit":1,"blade":0,"gun":0,"design":10,"plates":1,"rig":0,"level":0,"contract":2,"crawl":false}; now={"credits":75,"kit":1,"blade":1,"gun":0,"design":5,"plates":0,"rig":0,"level":0,"contract":2,"crawl":false}
  rejected transfer: both design records and backups intact; new private purchase not banked
PASS private probe / rescued, recaptured, appointed 10 -> 05
  forced slot 10 on #41, SaveAtPort=True; paid={"credits":55,"kit":1,"blade":0,"gun":0,"design":10,"plates":1,"rig":0,"level":0,"contract":2,"crawl":false}; now={"credits":25,"kit":1,"blade":1,"gun":0,"design":10,"plates":0,"rig":0,"level":0,"contract":2,"crawl":false}
  CONDITIONAL: attaching solo storage to private play replaced the paid plate on disk; original still fitted in-world
PASS private probe / accepted, appointed to a different 10
failures=0; conditional origin overwrites=2
```
