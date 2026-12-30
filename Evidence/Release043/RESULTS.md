# Flight 04.3 · Fire on the ship you chose

[Start here](../../START-HERE.md) · [Targeting card](Two-Ships.png) · [40 player captures](Contact.jpg) · [Test results](Acceptance.txt) · [Build checks](Build-Checks.txt) · [Checksums](SHA256SUMS.txt)

**Windows x64 playtest.** Double-click `D:\space pirates\PLAY-04-3.cmd`. Leave the console running. The portable copy is `Builds\Milestones\Flight-04-3.zip`. Extract it fully and run its `PLAY.cmd` in a new folder. Do not run `index.html` by itself. Earlier launchers and solo banks remain separate. Dock to save. Friends should use the same version on a trusted LAN or private VPN, not a public port.

**What changed from [04.2](../Release042/RESULTS.md):** A held button no longer fires at the next rival when your original target disappears. Check the ship number and make a new press to shoot at the replacement. Physical **Space** from the flight view still fires on key-down. No changes to weapons, damage, simulation, networking, audio or the four designs. [See the before/after match](../TriggerGuard/README.md).

## Playthroughs on the extracted ZIP

- **First run and restart.** [PortProof](../PortProof/run-kse03_xz/report.json) rendered every hull, bought equipment, stopped the process, restarted and recovered the 05 loadout with kit 1 and 165 credits. Clean disconnect and immediate re-entry also preserved it. [Interrupted launch](../PortProof/run-d9nag7re/report.json) exercised the disconnect card, an early retry and recovery. Negative controls correctly stopped on [missing Earth](../PortProof/run-86nyottu/report.json), [missing JS](../PortProof/run-ntisirgy/report.json), [missing index](../PortProof/run-rgkxf68b/report.json) and [occupied port](../PortProof/run-uts7_7a2/report.json). These four `ok: false` records are intentional.
- **Three-player private crew trial.** The joining officer could not take the helm. A player-controlled port battery ripped a rival’s curtain. Both sides saw the damage; docking was barred. Three seconds placed the tool; the operator went below and the robot finished the 15-second repair. Reconnection worked and closing the host returned peers to the menu. With **generated** audio, 38 frames reached a listener at berth. From the bow, 70 of 70 reached the nearby listener and none reached the distant one. No live microphones. [Flight, boarding and private-match details](../PortProof/voyages-uujh_bus/summary.json).
- **Four-player gunnery.** Withdrawing an order while an officer held Space on the K row produced no shot. On the next signal both the keyboard and pointer matched the order without spending ammunition. One deliberate press took the gunner from 70 to 69 rounds and put one 24-point hit through the fore curtain. [Checks](../GunSignal/run-nu97lw07/report.json) · [signal](../GunSignal/run-nu97lw07/shots/01-Helm.png) · [match](../GunSignal/run-nu97lw07/shots/03-Match.png) · [impact](../GunSignal/run-nu97lw07/shots/07-Torn.png).
- **Boarding.** All four Raid trials closed to 60 m, boarded and settled terms, promoted an officer, sent the prize to a deposit and recalled it. The table describes these runs, not a universal payout schedule. [BattleRead](../BattleRead/run-nypkgsh9/report.json) checked 4,157 HUD draws, including 1,491 with an active duel and 449 with terms. No mismatched HP, readiness or surrender actions were reported.

| Starting vessel | Captured vessel | Choice · cargo | High fps | Frame interval p95 |
|---|---|---|---:|---:|
| 02 Keelwing | Silk Knife | execute · 205 hold | 120.1 | 8.4 ms |
| 05 Silk Knife | Shearwater | accept · 160 hold | 120.3 | 8.4 ms |
| 10 Shearwater | Secondhand Ghost | execute · 205 hold | 120.4 | 8.4 ms |
| 24 Secondhand Ghost | Keelwing | accept · 160 hold | 120.5 | 8.4 ms |

**Performance scope:** the right-hand columns are separate short, two-ship helm samples, not the boarding fights. 1920 × 1080, High, Chrome, ANGLE D3D11, GeForce RTX 3080. These are browser callback intervals, not GPU timings, minimum requirements, low-end estimates or a native benchmark. [Raw samples](../PortProof/voyages-uujh_bus/Frames/Flight-High.json).

## Game rules and private networking

- [Deep regression](../Regression/deep-20261229T201033Z-qjrd4tsz/summary.json): 28/28, including mesh reachability, crew succession, repair, mining, open world and world soak. [PvP](../Regression/pvp-20261229T201431Z-v49t2gnc/summary.json): 7/7. The separate trigger trial passed 40/40; the crew signal trial passed 16,607 checks. Flight panel and focus suites passed 12 and 22 respectively. [Input comparison](../TriggerGuard/KeyParity/results.json): 45 controls, 146 cases, 636 checks and no divergent worlds.
- [Two loopback matches](../Armada/Release043/index.json) with 32 scripted seats split 12/12/8, about 26 seconds each. A [33rd seat](../Armada/Release043/cap.json) was denied. In aggregate: 16,076 snapshots, 16,154 remote commands, 42 shots, 108,758 of 108,758 eligible generated voice deliveries and no unexpected departures. Host rate 29.999 Hz in both; snapshot-gap p95 [103.775 ms](../Armada/Release043/battle.json) and [103.922 ms](../Armada/Release043/mirror.json). [Six authority handoffs](../Armada/Release043/handoff.json) inherited no walking input as helm thrust. Real TCP, **one machine and one harness process**; not a WAN test, 32 rendered clients, public matchmaking or a persistent hosted service.

## Packages and independent checks

All paths below are relative to `Builds/Milestones/`. The embedded file lists check content integrity, not publisher identity.

| ZIP | Payloads | Bytes | SHA-256 |
|---|---:|---:|---|
| `Flight-04-3.zip` | 97 | 146,681,165 | `24f68a8a809380a32a1a1386c321b6e1ccfe064f2f1e4af1f352508efe5d5cbe` |
| `Unity-04-3-source.zip` | 176 | 120,365,059 | `1bd6c42f32e89dcaf5ee85160ff14938652e121dc15521cd9cae3321e8474c9e` |
| `Solar-Cutthroats-04-3-developer.zip` | 418 | 212,578,643 | `08a6e7b675788c7f7b92e49673094ef5495f823cb2247af762210c0b6297232b` |

1. The permanent player passed `CHECK.cmd /here` against all 97 hashes. The extracted guides passed nine document checks, 81 links, seven isolated cards, 29 fragment landings, 69 images and three fonts with no outside requests. Strict dependency notices passed. The new bundle was accepted only after [checking all 44 modules and their imports](Release.json). The changed Flight modules are `flight.js` and `hud.js`. Restoring the two old modules reproduced the previous readable and retail builds. Restoring only `Instruments.cs` and `Panels.cs` reproduced the previous Windows host. The Unity source archive also changes `CanvasHud.cs`; both delivery archives include the updated field guide.
2. An independent developer-kit extract under `Source/Build 04.3/` rebuilt all 75 site resources and the Windows executable, then reproduced **all three ZIPs byte for byte** with the installed pinned dependencies. This is a same-machine test, not a fresh installation from the internet. The rebuilt [player](Source/Build%2004.3/Evidence/PortProof/run-mc7jii4p/report.json), [four-player signal](Source/Build%2004.3/Evidence/GunSignal/run-po3etars/report.json), [duel review](Source/Build%2004.3/Evidence/BattleRead/run-9bmokcfl/report.json) and both held-trigger cases passed. [Fleet rebuild](Source/Build%2004.3/Evidence/FleetProof/source-jr4j55x6/result.json): 34 inputs, 68 reproduced outputs. The [fitted ship library](../FittedFleet/RESULTS.md) is a separate art and inspection package.
3. **Unity 2022.3.57f1 / HDRP 14.0.11.** Managed player and editor API checks, 23 surface inputs, HUD and ten offline smoke-harness cases passed. The source and archive HUD probes agree through 3,600 repaints, 75,345 visible and 75,345 hidden button-centre tests. Flight runs the real shared C# rules but draws with Three.js/WebGL 2. Unity previously stopped at Editor licensing. No native build, native GPU measurements, in-Editor asset import or HDRP frame is claimed. Activate an eligible licence privately in Unity Hub and finish import before following the [native build](../../Tools/UnityReady/README.md) and [player capture](../../Tools/PlayerSmoke/README.md) instructions. Use the **workspace or developer kit** for the build scripts, not the project-only ZIP.

## Repeat without starting a game

From the main workspace in Git Bash. The first two check recorded outputs. The card comparison requires Pillow and the installed Windows fonts. The last reconstructs the previous and current bundles and verifies the old host from source using the local build toolchain. None starts Unity, the player or a match.

```sh
sha256sum --check --quiet Evidence/Release043/SHA256SUMS.txt
python -B Tests/Release043/receipts.py
python -B Tests/Release043/card.py --check
python -B Tests/Release043/verify.py --host
```

[Development and clean rebuild](../../DEVELOP.md) · [Trigger tests](../../Tests/TriggerGuard/README.md) · [Previous release](../Release042/RESULTS.md) · [Renderer and scope](../../Docs/Architecture.md)
