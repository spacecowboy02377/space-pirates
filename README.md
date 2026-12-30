# Solar Cutthroats • Earth orbit, 3000

The ship with the intact sails gets to choose the range. The ship with crew left below deck gets to go home.

## Play on Windows x64

If you have the **Flight** zip, extract it to a writable folder first. Double-click **PLAY.cmd**. Leave the console open. Flight Test opens a local game in your default browser; use current Edge or Chrome with hardware acceleration and WebGL 2. No SDK or downloads needed to play. If the tab did not open, use the `127.0.0.1` address printed in the console. Do not open `index.html` directly. The browser window is the game, not a stream or video.

**If it won’t start:** double-click **CHECK.cmd** beside **PLAY.cmd** in the extracted Flight folder. It checks for an incomplete extraction or missing files without changing the game. If a checksum fails, extract the original ZIP to a new folder rather than merging two builds.

**Offline manuals:** Open the [Captain’s handbook](Docs/Handbook.html) to find every station and mission guide. Start with [First voyage](Docs/First-voyage.html) for a step-by-step delivery and boarding drill. Learn about the [four ships](Docs/Shipyard.html), [crew stations](Docs/Stations.html), [fire control](Docs/Fire-control.html), [damage control](Docs/Damage-control.html) and [private matches](Docs/Private-match.html). These guides work without a connection. See [notices](Docs/Notices.txt) for third-party components.

On the development machine, `PLAY.cmd` first checks for a native Unity player in `Builds/Windows`. Otherwise it runs `Builds/Playtest/SolarCutthroats.exe`. **Flight Test uses the real C# simulation with a separate Three.js renderer. It is not the Unity HDRP build.** To run Flight specifically, use its executable.

* **First haul** — choose **02 Keelwing → Solo → Free sail → Set sail**. Press **N** for the nearest seam, then **Enter**. Let the pilot brake. **M** mines; wait until the hold fills. **P** heads home. When within 99 m and out of combat, **O** docks and sells the cargo. **G** goes ashore. Walk with **WASD** to the vendor, **U** for Trade.
* **First prize** — start **Raid**. **K** → **Ion drive** → **K**. **Space** fires the captain's lance. On *Disabled*, **Enter** to close, **B** at under 64 m. Fight on deck with **Space** or **F**. Review terms when offered, appoint your new captain and issue fleet orders with **J**. Keep a spare hand on repairs. Destroying the ship gets you less.
* **Controls** — **F1** opens the guide. Toggle **First Watch** there for solo coaching, or choose **Voyage log** to review pay, actions and losses. **Esc** for options or leaving. If the frame rate is low, try **Lean**. See [the field guide](Docs/Field-guide.md) for damage, suits, stations, the chart and progression.

**On the night side of Earth**, follow the amber rail lights. Look for the brass compass at the stern watch. In a boarding fight, the cyan chevron marks you and gold corners mark your selected opponent. Press **J** to switch targets. The upper gallery cuts away on your screen so you can see the deck beneath it.

## Private crews

Use a trusted LAN or private VPN. Every player runs **PLAY.cmd** from the same extracted Flight build. Keep the game tab and console open. Choose **one** way to run the match:

* **Play and host:** select **Host match**, pick your ship and crew, and open the match. Other players choose **Join crew**. They can take a berth on your ship, join a specific ship by its HUD number, or captain a rival. If you quit, the match ends.
* **Host without playing:** run **HOST.cmd** once on the computer that will stay on. Enter its private IPv4 address, TCP port, **R** for Raid or **F** for Free sail, and a new game-only code. Everyone, even someone playing on that PC, uses **PLAY.cmd → Join crew**. There’s no host ship: the first captain selects **Captain a rival ship**, chooses a design and sets the crew size. Share the **#** from that captain’s HUD, not the design number. Shipmates select **Join by ship number**. Other captains launch their own ships. Leaving a ship doesn’t end the match. The world resets after 90 seconds empty. Press **Enter** in the HOST window to end the match for everyone.

Share the private address, TCP port (default **28777**) and fresh 8–48 character code only with invitees. The address in the browser bar is **not** the multiplayer address. `127.0.0.1` is for this PC only. The crew code checks admission; traffic is **not encrypted**. Never forward the port or host publicly. There is no matchmaking, public server, anti-cheat or persistent online world.

Start with 3–12 hands per ship including AI; four or more recommended. Limit: 12 hulls including AI and rescue reservations, 32 connected players including a playing host. These are limits, not tested internet capacity. **Hold V** for proximity voice; rivals can hear you within 54 m. After a disconnect, try **Join crew** in the same tab within 90 seconds. A returning captain may now be an officer. See [Private match](Docs/Private-match.html) for roles and recovery.

## What is saved

**Dock before quitting.** Both Raid and Free sail automatically reload this hull’s most recent port save. Solo saves record credits, fitted gear and upgrades, and which contract you accepted, separately for each ship design. They do **not** checkpoint cargo, work toward a contract, a prize fleet or an in-progress battle. Private matches do not use solo saves.

Flight puts e.g. `Captain-02.json` and the previous valid `.json.bak` in `Builds/Playtest/Saves` beside the executable. Unity uses the `Saves` folder under `Application.persistentDataPath`. Close the voyage before starting a second solo session in the same design. Raid and Free sail automatically load the same bank for that hull. Free sail turns off raiders; it does not erase your progress. To move versions, close both games, back up the original `Saves` folder and copy the `.json` and `.json.bak` files together into the new Flight save folder. Do not include them when sharing a build.

## Project and builds

* **Unity source zip**: add the extracted `Unity` directory to Unity Hub. Use an activated **2022.3.57f1** editor with Windows build support. Let HDRP **14.0.11** and other packages finish importing. Choose **Solar → Prepare Orbit**, open `Assets/Scenes/Orbit.unity`, then **Solar → Validate Rendering**. Press Play, or **Solar → Build Windows x64**. The editor creates the scene and rendering assets on first preparation. If using a different editor path, set `UNITY_EDITOR` before running `Tools/Build-Unity.cmd`. The output is `Builds/Windows/SolarCutthroats.exe`.
* **Full workspace**: `Art/Locked/approved.json` identifies the approved 02, 05, 10 and 24 references. `Art/Shipyard/Source` contains editable ship scenes. `Unity/Assets` contains the runtime meshes, surface maps, Foley, scripts and editor builder. `Playtest` contains the second renderer and host. `Tests` holds executable checks; `Evidence` is for results, not saves. `Tools/Build-Flight.cmd` builds the standalone client. See [engineering notes](Docs/Architecture.md) for dependencies and testing.
* **Distribution**: `python Tools/package.py` with Python 3.11+ in the full workspace creates separate Flight and Unity archives after a full Flight build. Each has `SHA256SUMS.txt`. Only the Flight archive includes a playable binary. A source archive is not a precompiled Unity player.

## Credits and status

Original game assets and non-musical effects. Planet imagery adapted from NASA Earth Observatory, GSFC and the Scientific Visualization Studio; see [asset credits](Art/Observatory/inputs.json). No NASA affiliation or endorsement. Three.js and font licences are in `Builds/Playtest/Flight/licenses`; .NET redistribution notices are in `Notices` in the Flight archive. This is a development playtest, not a production-certified release. Do not treat a Flight screenshot or frame-rate reading as evidence of native Unity performance.
