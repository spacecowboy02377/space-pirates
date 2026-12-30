# Flight 04 · Release record

**[Play and first commands](../../START-HERE.md)** · [Both clients from source](../../DEVELOP.md) · [Offline guides](../../Docs/Handbook.html) · [Ship inspection](../../Art/Drydock/Drydock.html)

These results belong to the **Windows x64 Flight** package, built from the shared Unity simulation with a separate browser renderer. They are not native HDRP measurements. Tests used disposable saves and scripted inputs, not public game servers or physical microphones. `Frames/` contains 25 original PNG captures separated from the rolling QA directory. [Checksums](SHA256SUMS.txt) use paths relative to the project root.

## Try the same voyage

Use **02 → Solo → Raid**. Under K target the ion drive. Fire Space, then Enter to close on the disabled rival. Board inside 64 m with B. Fight immediately, using F as soon as the sidearm is ready or Space within blade range. Settle terms before appointing a captain. In the private test the former captain became a deckhand without steering permission. A real second player slot took command, obeyed a flagship navigation override, regained steering on release and eventually deserted at −20% power.

| Ship · clean frame | FPS / p95 ms · with HUD | Rival | Boarding range | Sidearm inputs | Tested choice · cargo |
|---|---:|---|---:|---:|---|
| [02 Keelwing](Frames/Hull-2.png) | [120.3 / 8.4](Frames/Orbit-2.png) | Silk Knife | 60 m | 4 | execute · 205 hold |
| [05 Silk Knife](Frames/Hull-5.png) | [120.2 / 8.4](Frames/Orbit-5.png) | Shearwater | 60 m | 5 | accept · 160 hold |
| [10 Shearwater](Frames/Hull-10.png) | [116.9 / 8.4](Frames/Orbit-10.png) | Secondhand Ghost | 59 m | 4 | execute · 205 hold |
| [24 Secondhand Ghost](Frames/Hull-24.png) | [119.3 / 8.4](Frames/Orbit-24.png) | Keelwing | 60 m | 5 | accept · 160 hold |

[Live shots and decisions](Prize.json) · [Helm samples](Flight-High.json) · [Private match](Private.json) · [Command transfer](../FleetQA/run-2026-12-29T15-00-07-891Z/fleet.json) · [Lookout and defence](../ScreenQA/2026-12-29T15-00-50-238Z-q6HORX/screen.json)

- Boarding and helm samples are separate runs. The capture test records the boarding screenshot during the first sidearm recovery, not before the first shot. Waiting for it before firing could lose a close five-shot duel. No defender cooldown was changed for these captures. The holds are observed outcomes, not a guarantee of every captain's reward.
- Three browser contexts on one PC exercised host, officer and rival. Generated speech packets: 70 transmitted near the bow, 70 delivered nearby, zero outside the radius. The officer tore a rival curtain, both crews saw damage, combat blocked docking, and the robot finished after deployment. Reconnect and host departure passed. [Private match instructions](../../Docs/Private-match.html).
- A separate [transport exercise](../Armada/release-04-A/index.json) used 32 simulated seats, not 32 graphical clients. [Cap and replacement](../Armada/release-04-A/cap.json) · [battle](../Armada/release-04-A/battle.json) · [repeat](../Armada/release-04-A/mirror.json) · [authority handover](../Armada/release-04-A/handoff.json). No WAN, NAT traversal, public matchmaking or public-service security claim.

## Build and persistence gates

- [Extracted ZIP](../PortProof/run-a_8g2s7o/report.json): all four first launches, controls, seven help cards, 29 guide destinations, repeated lease release and 05's suit + 165 cr across a process restart. [Abrupt interruption](../PortProof/run-fvtlcqoj/report.json): early retry stayed on the recovery card. After restart 24 kept its suit and 165 cr, 02 its blade and 150 cr; held keys did not replay. Dock to bank. Unbanked cargo is not a checkpoint.
- [Launch failures](../StartupCandidate/Stage-V/audit.json): 21 cases using the same shipped browser bundle, including a correct WebGL refusal. [Cancellation and retry](../Reembark/r04b-cold/result.json) exercised the source. [Context restoration](../RenderRecovery/release-V/result.json) and [post effects](../RenderRecovery/release-V-optics/result.json) used software WebGL, not native HDRP.
- Shared rules: [deep and world soak](../Regression/deep-20261229T143052Z-or1jtyhz/summary.json), 28/28, and [PvP](../Regression/pvp-20261229T143052Z-b9bbscp9/summary.json), 7/7. These are distinct from clean-package launches.
- Private source kit: 328 payloads including all 176 Unity-source package files. Extracted into a new directory with spaces, provided the already-installed locked Node dependencies, ran `Tools\Build-Flight.cmd` and `python -B Tools/package.py both`. EXE, all 75 site files and both resulting ZIPs matched the originals **byte for byte**. Only the kit's port documentation and corresponding checksum changed afterwards. The [rebuilt game](Source/Build%2004/Evidence/PortProof/run-wv9aius7/report.json) and [interruption test](Source/Build%2004/Evidence/PortProof/run-ik3ypqk9/report.json) passed; the gate also detected missing Earth, JS, index and an occupied port. The build used Node 20.11.0 and .NET SDK 10.0.404 targeting .NET 8. This does not test downloads on a new PC.
- Managed HDRP 14.0.11 player/editor checks and the ten smoke-harness tests passed from that extraction. The last actual Unity build attempt stopped at licensing. [Native build steps](../../Tools/UnityReady/README.md) and [on-device test](../../Tools/PlayerSmoke/README.md) still require an activated editor.

## What performance and geometry tests do not prove

- The table contains short two-vessel **1920×1080 High** samples on an RTX 3080. These are not minimum specifications. The [12-vessel render test](../FleetPerf/Release04-B/report.md) and [identical-build repeat](../FleetPerf/Release04-repeat/report.md) used an offline packet tape at 1280×720. They are not a 144-player network match. No increase in warmed empty geometry, textures or shader programs over five replacement cycles. Same-build CPU submission and GPU timer variations exceeded alert thresholds; these comparisons returned 2, even with stable wall frame pacing.
- Matched [full detail](../FleetPerf/Release04-full/report.md) vs [distant tier enabled](../FleetPerf/Release04-fleet/report.md): High packed median fell from 1,371 to 871 draws and from 4,186,228 to 1,869,592 triangles. Wall p95 was 8.4 ms for both. Extra resident geometries and 13 more textures, plus fluctuating submission/GPU times, mean **less geometry, not a demonstrated FPS uplift**. The matched controls in `Full/` and `Fleet/` differ only in the optional shipyard load flag.
- [Original strict clearance audit](../CrestCurrent/Release04/results.json) reproduced the [prior report](../CrestCurrent/report.md) byte for byte. 43 of 7,528 launch cases crossed raised fittings on 02, 10 or 24. All 43 produced rival wounds. No battery self-contact or blocked repair was observed. This is an unresolved decorative geometry check on these frozen packages, not 43 missed shots.
