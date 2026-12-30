# Solar Cutthroats · Developer kit 04.5

This archive is the build source for **two clients**, not an installer. To play without developer tools, extract **Flight-04-5.zip** separately and double-click `PLAY.cmd` there. Keep this source away from a live copy and its saves.

## Build the Windows Flight client

1. Extract the entire source kit to a new writable folder. Open **Command Prompt** in that folder. Paths with spaces are supported. Use Windows x64, Node 20 with npm, and a .NET SDK with .NET 8 targeting, ASP.NET Core and `win-x64` publishing support.
2. Run `Tools\Build-Flight.cmd`. On a clean machine the first build restores locked npm packages with install scripts disabled and may obtain .NET packs. The script first regenerates the cabin, deck and robot from `Compartment.cs`, then builds the site and publishes the standalone host. Stop if it returns an error.
3. Run `PLAY.cmd`. Keep the console open. Choose **Solo → Raid → Set sail**, or use **Free sail** to learn mining without raiders. The [handbook](Docs/Handbook.html) works offline. Flight uses a local C# process and Three.js/WebGL 2 in your browser, **not** the Unity renderer.

The site is in `Builds\Playtest\Flight`. Never open its HTML directly. Do not expose the local bridge or host a public service. Private peers need the same protocol-4 build; use a trusted LAN or private VPN. Leave your normal save folder alone during QA.

## What to edit

| Area | Source |
|---|---|
| Sailing, damage, repairs, station and rank rules, trade | `Unity/Assets/Scripts/Simulation/` |
| Sessions, actions, host authority and network | `Unity/Assets/Scripts/Session/`, `Unity/Assets/Scripts/Network/` |
| Native rendering, effects and controls | `Unity/Assets/Scripts/Rendering/`, `Client/` and `Art/` under the same scripts folder |
| Native startup and build | `Unity/Assets/Editor/`, `Unity/Packages/manifest.json` |
| Flight host, browser renderer and build | `Playtest/Host/`, `Playtest/src/`, `Playtest/build.mjs` |
| Four editable ship scenes | `Art/Shipyard/Source/{02,05,10,24}.blend` — Blender 5.2; the paint maps are packed |
| Locked concept references | `Art/Locked/approved.json` and its image folders. 02/05/10 use Broadside-v2; 24 uses Ghost-v3. |
| Runtime ship exports | `Art/Shipyard/Web/`, `Art/ShipLOD/Web/` and `Unity/Assets/Resources/Fleet*/` |
| Parametric fleet and distant models | `Art/Shipyard/`, `Tools/ShipLOD/` and `Art/Anchors/fleet.json` |
| Fittings and ship menu art | `Art/Heraldry/`, `Tools/Heraldry/`, `Art/HullPortraits/` |
| Flight mesh coordinates | The bow is +Z. Three.js mirrors Unity X. Preserve the combat anchors and both near and distant damage roots. |

The clients compile the **same** session and simulation sources. Don't duplicate a rule in JavaScript. A change to a Blender scene does not automatically replace a GLB, a Unity mesh stream or a measured combat anchor. The development workspace retains prior iterations, extended tests, the offline Drydock and large raw sources. No player profiles, cached packages, Unity installation, account data or runtime binaries are bundled here.

## Rebuild the art without touching the working assets

The packed Blender scenes are editable **base hulls**. The game attaches the ornaments as separate geometry under the Bow and Stern damage roots. To inspect a complete model, import `Art/Shipyard/Web/NN.glb` and `Art/Heraldry/NN/NN.glb` at the same origin, rotation and scale in a blank Blender scene. See the [fitting format](Tools/Heraldry/README.md). The version 04.1 fittings sit closer to the original hulls; combat and collisions are unchanged.

- **02 Keelwing:** [Meridian bird and dial](Art/Heraldry/02/proof.png)
- **05 Silk Knife:** [Unchanged fittings](Art/Heraldry/05/proof.png)
- **10 Shearwater:** [Firewake cheeks and crown](Art/Heraldry/10/proof.png)
- **24 Secondhand Ghost:** [Hourglass and arch](Art/Heraldry/24/composite.png)
- **Crew, anchorage and merchants:** [Harbor models](Art/Harbor/Renders/Harbor.jpg). The geometry comes from `Art/Harbor/`. `Art/Foley/` synthesizes the action sounds; this does not use a microphone, music or a sample library.

Use Python 3.11+ with NumPy and Pillow. The reference environment is Windows x64, Python 3.14.9, NumPy 2.5.5 and Pillow 13.0.0. Binary comparisons can be sensitive to floating-point and codec versions. Do not use `-O`. Run from the kit root:

```bat
python -B Tools\FleetProof\rebuild.py --world --keep
python -B -m unittest discover -s Tests\SourceKit
python -B Tools\Heraldry\compile.py --check
python -B Tests\HullPortraits\check.py
python -B Tests\HullPortraits\parity.py
python -B Tests\HullPortraits\sheet.py
```

The first command starts with recipes, not finished meshes. It runs the near hull, reduction, fitting and engraving programs in a new `Evidence/FleetProof/source-*/` directory. It verifies 38 outputs against both clients, including four copies of the broadside art. `--world` adds ten character/location assets and 20 sound effects. `--keep` retains the scratch files and `result.json`. After intentional edits, expect comparisons against the shipped outputs to **fail**; inspect the differences before replacing anything. Never run `studio.py` over a scene you've edited. To check the packed scenes read-only, use `blender -b --factory-startup --disable-autoexec --offline-mode --python-exit-code 1 --python Art/Shipyard/check_source.py` with Blender 5.2 on PATH. After building Flight, `python -B -m unittest discover -s Tests\Heraldry` checks both attachment readers using the installed JS and .NET dependencies.

## Verify a clean build

Run these from the root. The first three need only .NET and exercise shared behavior; no Unity Editor or live server is required.

```bat
dotnet run --project Tests\Simulation -c Release
dotnet run --project Tests\Session -c Release
dotnet run --project Tests\Trials -c Release -- short
```

Before playing in a newly built directory, verify it with a disposable profile. You'll need Python 3.11+, Pillow, websockets 15+, psutil 6+, pywin32, locked Playtest dependencies and local Edge or Chrome. The first command checks all four hulls, equipment persistence across two processes and the manuals. The second checks both saved hulls on reconnection after an interruption. The third flies the four ships, boards and sells ore. Run the commands one at a time on an unplayed build; keep ports 39494 and 39513 free. These commands use loopback. The **optional** three-player test starts an extra LAN listener; see [private QA instructions](Tests/PortProof/README.md) first.

```bat
python -B Tests\PortProof\run.py --stage=Builds/Playtest
python -B Tests\PortProof\run.py --stage=Builds/Playtest --interruption
python -B Tests\PortProof\voyages.py --stage=Builds/Playtest
dotnet run --project Tests\GunSignal -c Release --disable-build-servers
dotnet run --project Tests\TriggerGuard -c Release --disable-build-servers
python -B Tests\BattleRead\check.py --stage=Builds/Playtest --all
```

The last three commands test [crew orders](Tests/GunSignal/README.md), [held triggers](Tests/TriggerGuard/README.md) and the [boarding HUD](Tests/BattleRead/README.md). An optional four-player run (`python -B Tests\GunSignal\check.py --stage=Builds/Playtest --private`) uses live TCP and keyboard/pointer input. Run only on a trusted network: like Host match, it opens a temporary listener. No microphone needed.

After publishing Flight, `python -B Tools\package.py both` creates standalone Flight and Unity-source archives under `Builds`. Check `Docs/Notices.txt` and review the dependency notices again if you change dependencies or runtime versions. Never ship your played folder. With the original ZIPs nearby you can compare the release inputs and every rebuilt browser asset:

```bat
python -B Tests\SourceKit\check.py ..\Solar-Cutthroats-04-5-developer.zip ..\Flight-04-5.zip ..\Unity-04-5-source.zip --rebuilt Builds/Playtest --art
```

`--exact-host` also requires identical EXE bytes. The reference used .NET SDK 10.0.404 targeting .NET 8 and Node 20.11.0. Compiler, runtime pack, compression and SDK changes can affect host bytes; an identical browser bundle alone does not prove that the host runs. Repack a clean copy of this source kit with `python -B Tools\developer_kit.py --output Builds\My-developer-kit.zip` before opening the Unity project. Use a new filename; the packer refuses existing outputs.

## Check the stern watch and the night crossing

After building Flight, run these from the kit root in Windows Command Prompt. The packet recorders target the .NET 8 SDK specified in their own directories. For the browser replays use local Chrome or set `GAME_BROWSER` to a compatible Chromium executable. Use a fresh output directory each time. The replay packets come from local in-memory sessions, not saved profiles or a public match.

```bat
mkdir Evidence\Deck
pushd Tests\Binnacle
dotnet run -c Release -- ..\..\Evidence\Deck\Crew.json
popd
pushd Tests\Umbra
dotnet run -c Release -- ..\..\Evidence\Deck\Lap.json
popd
dotnet run --project Tests\Fitout -c Release -- Art\Fitout
python -B Art\Shipyard\cutaway.py --check
node Tests\Sextant\scope.mjs Evidence/Deck/Watch Builds/Playtest/Flight Evidence/Deck/Crew.json --visibility
node Tests\Binnacle\deck.mjs Evidence/Deck/Crew.json Evidence/Deck/Raid Builds/Playtest/Flight --party
node Tests\Umbra\sun.mjs
node Tests\Umbra\voyage.mjs Evidence/Deck/Lap.json Evidence/Deck/Transit Builds/Playtest/Flight
```

`cutaway.py` reconstructs the stern with and without its upper level. It does not write hulls. The browser checks use the source renderer with your published assets, not the retail executable. Inspect `Watch/sight.json` for the projected bodies with the ship alone and with other crew present. `twins.json` verifies that cutaways stay local when two ships share a design. Use the player checks above as well.

## Test the private host and cabin alarms

The Flight ZIP puts `HOST.cmd` alongside `PLAY.cmd`. From a development build run `Builds\Playtest\SolarCutthroats.exe --harbour --setup` instead. The operator is not a crew member. Keep the default loopback address for local tests. See [Private crews](README.md#private-crews) before using a trusted LAN or VPN. No public or persistent game service is needed.

From a clean kit with Flight built, close other test browsers, use .NET SDK 8.0.408 under `Tests\Harbour`, and choose a new output folder each run. These tests use loopback and generated voice samples, not the microphone. `party.mjs` drives three isolated players in Chrome. The lamp tests use real C# snapshots but bundle the renderer from source for measurement. The last command replays each control twice to check noise.

```bat
pushd Tests\Harbour
dotnet run -c Release -- ..\..\Builds\Playtest\SolarCutthroats.exe
popd
node Tests\Harbour\party.mjs Builds\Playtest\SolarCutthroats.exe Builds\Playtest\Flight Evidence\PartyA
mkdir Evidence\LampA
dotnet run --project Tests\RedWatch -c Release -- Evidence\LampA\frames.json
node Tests\RedWatch\browser.mjs Evidence\LampA\frames.json Evidence\LampA\directions
node Tests\RedWatch\aa-test.mjs Evidence\LampA\frames.json Evidence\LampA\controls
```

## Native Unity HDRP

This is source, not a verified Unity player. Start with `Tools\UnityReady\READY.cmd --project-only`. Use a licensed Unity **2022.3.57f1** editor with Windows x64 Mono support. Open the `Unity/` directory, let the package restore and HDRP 14.0.11 import finish and close the editor before a batch build. See the [build gate](Tools/UnityReady/README.md) and [native smoke test](Tools/PlayerSmoke/README.md). A managed compile does not prove a native frame.

```bat
Tools\UnityReady\READY.cmd --build
python -B Tools\PlayerSmoke\run.py --solar-player-smoke
```

Run the last command only after activation and a successful build. It creates an isolated project copy and opens a visible native test player. The supplied Flight and Unity clients intentionally have separate renderers. Keep your Hub credentials private.
