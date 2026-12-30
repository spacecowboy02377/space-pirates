# Handover regressions

The authoritative hand keeps its allegiance only while reserved and alive. Death, overthrow, capture and recommissioning clear the same flag; a disconnected rebel cannot fight for either side on autopilot. Helm input is neutralized only on reclaim. The watch retries guarded Dock only while the current fleet order is Anchorage, then clears the order and casts off. The Navigation arrival change is a separate owner's dependency.

## Reproduce offline (Git Bash, installed .NET 8)

```bash
cd 'D:/space pirates/Tests/Succession'
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1 DOTNET_NOLOGO=1
out='D:/space pirates/Evidence/HandoverFix/replay'
run() {
  local project="$1"; shift
  dotnet build "../$project" -c Release --artifacts-path "$out" --disable-build-servers -p:UseSharedCompilation=false -p:UseAppHost=false -p:NuGetAudit=false -p:RestoreConfigFile='D:/space pirates/Tests/Succession/NuGet.Config' -v:q &&
    dotnet "$out/bin/$project/release/$project.dll" "$@"
}
run Flotilla --resume-steering
run Succession hostile-resume
run TradeAudit empty-bot-escort-can-rearm-at-port
run HandoverFix
```

## Before the changes (original harnesses, private binaries)

```text
Flotilla --resume-steering
resume neutral frames=600..612 id=2 ship=34 inheritedYaw=-1.000 ticksLeft=12 turnDeg=0.000
resume idle frames=600..612 id=2 ship=34 inheritedYaw=-1.000 ticksLeft=12 turnDeg=22.689
FAIL Resuming with no input turned 22.689 degrees vs 0.000 with neutral input; caretaker steering survived authority transfer
exit=1

Succession hostile-resume
FAIL hostile-resume: resumed=True officerRebel=False captain=#3 loyal=#5 officer=#3 officerKills=0 frame=9
1 scenarios: 0 passed, 1 failed, 0 errors.
exit=1

TradeAudit empty-bot-escort-can-rearm-at-port
FAIL empty-bot-escort-can-rearm-at-port: 90s after order home: range=77.2m, lock=0.0s, order=0, docked=False, bot captain=True, ammo=0/70
1 cases: 0 passed, 1 failed, 0 errors
exit=1
```

## After the changes

```text
Flotilla --resume-steering
Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:02.38
resume neutral frames=600..612 id=2 ship=34 inheritedYaw=0.000 ticksLeft=-600 turnDeg=0.000
resume idle frames=600..612 id=2 ship=34 inheritedYaw=0.000 ticksLeft=-600 turnDeg=0.000
PASS manual helm has neutral steering on resume
exit=0

Succession hostile-resume
Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:02.24
PASS hostile-resume: resumed=True officerRebel=True captain=#5 loyal=#5 officer=#3 officerKills=0 frame=9
1 scenarios: 1 passed, 0 failed, 0 errors.
exit=0

TradeAudit empty-bot-escort-can-rearm-at-port
Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:02.31
PASS empty-bot-escort-can-rearm-at-port
1 cases: 1 passed, 0 failed, 0 errors
exit=0

HandoverFix 
Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:02.36
PASS fresh-input-through-watch
PASS successor-input-through-rejoin
PASS loyal-succession-while-rebel-away
PASS coalition-won-while-away
PASS fallen-while-away
PASS wreck-while-away
PASS relaunch-while-away
PASS recruited-while-away
PASS rescued-while-away
PASS expired-rebel-berth
PASS service-once-then-return
PASS release-cancels-service
PASS retask-cancels-service
PASS human-helm-and-live-orders
PASS wait-for-away-crew
exit=0
```

Additional passes (see `controls.txt`): HandoverFix 15, Succession 35, TradeAudit 6, Session 18, PrizeAudit 43, Simulation 31. TradeAudit controls are targeted, not the full suite. Full Flotilla loopback: 6 resumes, 3 handovers; all reported bad outcomes zero. `HandoverFix` closes real IPv4 loopback sockets and applies orders through the host. Its prize fixtures place and disable ships and set initial supplies; they do not simulate a reconnect or a dock by rewriting the outcome.
