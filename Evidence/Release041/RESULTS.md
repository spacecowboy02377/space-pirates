# Flight 04.1 · Release record

[How to play](../../START-HERE.md) · [Developer instructions](../../DEVELOP.md) · [First voyage](../../Docs/First-voyage.html) · [All 33 captures](Contact.jpg) · [SHA-256](SHA256SUMS.txt)

The Windows game uses the Unity project's **real C# session and simulation** and its own WebGL renderer. It is not a Unity player. This release refits 02, 10 and 24 without changing the approved hulls, 05, network code or game rules. The [geometry comparison](../Fairlead/README.md) found 43 → 0 ordinary path crossings. Deliberate shots at raised ornaments can still appear to graze them. Use the same version for everyone in a private match.

## Downloads in the workspace

| File | Purpose | Contents, not counting each ZIP's checksum list |
|---|---|---:|
| [Flight-04-1.zip](../../Builds/Milestones/Flight-04-1.zip) | Windows x64 game and offline guides. Extract the entire folder. | 97 files |
| [Unity-04-1-source.zip](../../Builds/Milestones/Unity-04-1-source.zip) | Unity 2022.3.57f1 / HDRP 14.0.11 source project, not an EXE | 176 files |
| [Solar-Cutthroats-04-1-developer.zip](../../Builds/Milestones/Solar-Cutthroats-04-1-developer.zip) | Both clients, art sources, editable ship scenes, generators and focused tests | 403 files |

The installed player passed `CHECK.cmd /here`. `PLAY-04-1.cmd` opens this extraction; the older `PLAY-04.cmd` and its separate save location remain intact. These ZIPs are **clean**, not copies of a played folder. Run `sha256sum --check --quiet Evidence/Release041/SHA256SUMS.txt` in Git Bash from the project root to verify the handoff.

## Playthrough

[Voyage receipts](Voyages.json) · [Helm measurements](Flight-High.json) · [Prize decisions](Prize.json) · [Three players](Private.json)

| Helm view · without HUD | With HUD · fps / p95 ms | Rival | Boarding | Sidearm inputs | Decision · cargo |
|---|---:|---|---:|---:|---|
| [02 Keelwing](Frames/Hull-2.png) | [120.3 / 8.4](Frames/Orbit-2.png) | Silk Knife | 60 m | 4 | execute · 205 hold |
| [05 Silk Knife](Frames/Hull-5.png) | [120.3 / 8.4](Frames/Orbit-5.png) | Shearwater | 60 m | 5 | accept · 160 hold |
| [10 Shearwater](Frames/Hull-10.png) | [120.4 / 8.4](Frames/Orbit-10.png) | Secondhand Ghost | 59 m | 4 | execute · 205 hold |
| [24 Secondhand Ghost](Frames/Hull-24.png) | [120.4 / 8.4](Frames/Orbit-24.png) | Keelwing | 60 m | 5 | accept · 160 hold |

- **Raid.** Choose the ion drive in K, press Space to disable it and Enter to approach. Board with B inside 64 m and fire F as the sidearm recovers. The test captures [the duel](Frames/Prize-Boarding.png) during the first recovery. Waiting to take a screenshot *before* firing can lose the five-shot duel. [Terms](Frames/Prize-Terms.png) → [appoint](Frames/Prize-Prize.png) → [issue orders](Frames/Prize-Fleet.png). Release and recall passed. The hold numbers are specific results, not fixed rewards for these hulls.
- **Free sail.** [Walk the cabin](Frames/Below.png), visit the [market](Frames/Market.png), buy the suit and return to the ship. [Choose ore](Frames/Chart.png) → [mine](Frames/Mine.png) → [bank 84 at port](Frames/Delivered.png). The run also checked deck, gun and EVA views.
- **Private match.** Three browser contexts on this PC exercised host, officer and rival with ordinary controls. The officer could not steer. The [battery](Frames/Crew-Gunner.png) tore a rival sail, both crews saw it, combat denied docking and the [robot](Frames/Crew-Nanites.png) finished after a three-second placement and fifteen-second repair. Rejoin and host departure passed. Generated voice: 71 frames transmitted at the bow, 71 received nearby, zero outside the radius. No hardware microphone or public server was tested. [Private play instructions](../../Docs/Private-match.html).
- **Measurements.** The table uses 1.8-second 1920×1080 High two-ship samples, Chrome / D3D11 / RTX 3080. Frame intervals are browser animation callbacks, not GPU-only times, a full battle benchmark or a promise on other hardware. Boarding was measured on separate approaches. [Previous 04 tests](../Release04/RESULTS.md) include 12-vessel render stress, timing noise and a separate 32-seat transport replay. These were not 32 graphical clients or native HDRP runs.

## Verification

1. [Extracted player](../PortProof/run-zrwxm70o/report.json): four launches, keyboard, help cards, clean disconnect and seat reacquisition. An actual process restart retained 05's kit and 165 credits. [Forced interruption](../PortProof/run-6wrzcg83/report.json) kept the recovery UI on early retry; 24 retained suit and 165 cr, 02 blade and 150 cr. No held movement replay. Unbanked cargo is not a checkpoint. Fault injection **expected a failure** for missing [Earth](../PortProof/run-6htazgg8/report.json), [script](../PortProof/run-rt8u32hz/report.json), [index](../PortProof/run-offe8fts/report.json) and [occupied port](../PortProof/run-8pp9dyrm/report.json). Each was caught before a false pass.
2. [PvP](../Regression/pvp-20261229T164712Z-4k68ygge/summary.json) 7/7 · [deep and world soak](../Regression/deep-20261229T164757Z-fqs4ji1v/summary.json) 28/28. The strict [art and bundle comparison](../Fairlead/graph.json), runtime notices and archive checks passed. Guide verification reached 81 links, 29 anchors, 69 images and three fonts without outside requests.
3. **Independent rebuild.** Extracted the kit into a new directory with spaces. Supplied only the locked dependencies from the installed cache, not a global development site. Node 20.11.0 and .NET SDK 10.0.404 targeting .NET 8. Ran the supplied Windows build, both packages and developer archive builder. The EXE, 75 site files and **all three ZIPs matched byte for byte**. [Rebuilt player](Source/Build%2004.1/Evidence/PortProof/run-_ilhxz6r/report.json) · [restart](Source/Build%2004.1/Evidence/PortProof/run-o_s9lg1n/report.json) · [second four-hull solo run](Source/Build%2004.1/Evidence/PortProof/voyages-p3a8f65t/summary.json). These used disposable profiles. No package downloads or second PC tested.
4. `python -B Tools/FleetProof/rebuild.py --world --keep` used 34 recipe inputs to recreate 68 files, including all four ships, distant tiers, fittings, portraits, crew, market, port and 20 generated effects. The [workspace](../FleetProof/source-w433zcgq/result.json) and [clean kit](Source/Build%2004.1/Evidence/FleetProof/source-22g7015q/result.json) receipts match. Blender checked all four packed base scenes separately. Rebuilding meshes from recipes does not automatically apply edits made by hand in Blender.
5. Managed Unity code, rendering contracts and the ten offline smoke-harness checks passed. **A native launch is still unverified.** Unity stopped at licensing. Activate an eligible licence privately in Unity Hub first. Use the [native build preflight](../../Tools/UnityReady/README.md), then the [on-device smoke test](../../Tools/PlayerSmoke/README.md). Do not infer Editor import, HDRP pixel quality, device audio or frame rates from Flight results.
