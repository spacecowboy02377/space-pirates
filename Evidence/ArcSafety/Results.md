# Broadside and combat locks

Shared C# rules, offline Release runs from `D:/space pirates`. No controller, watch, round table, projectile flight, or docking code changed. No changes to RigTrial or TradeAudit, no `--write`, Unity launch, player saves, or shared build output. Logs here start with the actual command and end with its exit code. CSV links in RigTrial's console output refer to its export mode, **not** new exports.

## Reproduction and result

- [RigTrial before](before-RigTrial.txt), [after](after-RigTrial.txt): exit 1 → 0. The inward-trim scenario went from 8/8 inward launches and 8 opposite-side hits to **0/8 and 0 hits**. All 1,152 neutral gate checks retained their outcomes (384 accepted, 768 rejected). Apart from the inward-launch result line, the measured reports matched exactly.
- The 24,576-shot range grid was unchanged. Crossing targets: 1,024/1,024 hits at 65 m; 247/1,024 (24.1%) unmarked and 586/1,024 (57.2%) marked at 450 m. These are bench results, not live-player odds.
- [ArcSafety before](before-ArcSafety.txt) is the initial muzzle matrix; [after](after-ArcSafety.txt) also covers marks, escort attribution, guidance and non-battery weapons. Across four hulls, eight slots, both axial directions and four rounds: 512 launches, 1,024 refusals, **0** out-of-arc launches (minimum signed dot 0.120619) and **0** charged refusals. Of 16 crossing shots, 12 neutral solutions were rejected and could immediately fire with legal countertrim. All eight suggested alternative battery swaps fired.
- [TradeAudit before](before-TradeAudit.txt), [after](after-TradeAudit.txt): both requested cases failed then passed. [Additional controls](controls-TradeAudit.txt) passed for ordinary fire, defending an active mine and post-combat bot service. No claim about the other audit cases.
- [GunDirector](after-GunDirector.txt) and [Geometry](after-Geometry.txt) passed with output identical to their [director](before-GunDirector.txt) and [geometry](before-Geometry.txt) baselines. Includes 144 measured launches, 265 traverse/range probes, 60 crosswind flights, 144 turns followed by live fire, and four hulls' physical gun and drive contacts.

## Rule details

`World.Fire` requires both the selected sightline and the **actual initial bolt velocity** to have an outward projection of at least .12. It applies target lead, wind compensation and both trim axes before the second check, ahead of ID allocation, shot creation, costs, effects or timers. No retry, angle clamp or redirected shot. The old neutral port control at a .121 lock actually launched at .109293 (see [historical trim data](../RigTrial/trim.csv)). To preserve that neutral control without weakening the gate, automatic wind compensation fades linearly from full strength at .16 to zero at the .12 traverse stop. Lead, player trim, gusts during flight and missile guidance remain unchanged. `GunDirector` shares that launch calculation, including the real muzzle wind for immediate station changes. Turn advice rotates the target velocity and current wind with the bearing and allows for hired gunner trim.

A successful mark keeps its 14 s duration and commits the spotter, not the marked ship. A fired round commits the shooter and target as before. Only an actual bot battery shot under a bot skipper's inherited, still-matching flagship focus also commits the flagship. Hostile actors lose departure grace and renew the 32 s combat lock. Invalid marks, focus selection, dry fire and independent human command do not transfer that lock. The checks exercise real `World.Act` / `Step`, including docking after expiry.

## Repeat

Use a fresh, dedicated artifacts directory for each run. For example, in Git Bash:

```bash
cd 'D:/space pirates'
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1
art="D:/space pirates/Evidence/ArcSafety/.runs/repeat-$$"
for project in RigTrial ArcSafety GunDirector Geometry; do
  dotnet run --project "Tests/$project" -c Release --artifacts-path "$art/$project" -p:UseSharedCompilation=false -p:NuGetAudit=false || exit 1
done
dotnet run --project Tests/TradeAudit -c Release --artifacts-path "$art/TradeAudit" -p:UseSharedCompilation=false -p:NuGetAudit=false -- spotter-cannot-instantly-dock flagship-cannot-dock-behind-escort-fire
```

[Source hashes](sources.sha256) cover the two changed rule/guidance files and the new test project, not unrelated concurrent work.
