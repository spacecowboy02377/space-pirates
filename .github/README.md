# Solar Cutthroats · Space Pirates

**[Download Flight 04.5 for Windows x64](https://github.com/spacecowboy02377/space-pirates/releases/download/flight-04.5/Flight-04-5.zip)** · [All downloads and checksums](https://github.com/spacecowboy02377/space-pirates/releases/tag/flight-04.5) · [Gameplay captures](../Evidence/Release045/Contact.jpg)

Sail around Earth, mine ore, fire a broadside and board a rival ship. Take the helm solo with hired hands, or bring friends aboard to man the guns and patch the hull.

## Play

1. Download **Flight-04-5.zip** above, not GitHub’s **Source code** archive. Extract the whole ZIP to a new writable folder.
2. Run `CHECK.cmd` to verify the files, then double-click **`PLAY.cmd`**. Keep the console open. If no tab appears, copy the full `127.0.0.1` address it prints into Edge or Chrome. Use hardware acceleration and WebGL 2. No Unity installation is needed.
3. Pick **Solo → Free sail** to learn the controls or **Raid** for a fight. **F1** opens the guide. In Free sail, press **N**, then **Enter** to approach ore. Once stopped, press **M** to mine, **P** to return home and **O** to dock within 99 m.

**Private matches:** Everyone needs the same Flight build. Use a trusted LAN or private VPN only. The connection is not encrypted; never forward a port to the internet. [Crew setup](../Evidence/Release045/Harbour.png) · [Field guide](../Docs/Field-guide.md)

![Studio renders of Keelwing, Silk Knife, Shearwater and Secondhand Ghost](../Art/FittedFleet/Plates/Fleet.jpg)

## Build and edit

| Task | Where to start |
| --- | --- |
| Build Flight from source | [Developer guide](../DEVELOP.md) · [Portable developer kit](https://github.com/spacecowboy02377/space-pirates/releases/download/flight-04.5/Solar-Cutthroats-04-5-developer.zip) |
| Work on the Unity client | [Unity 2022.3.57f1 / HDRP source](https://github.com/spacecowboy02377/space-pirates/releases/download/flight-04.5/Unity-04-5-source.zip) · [Windows setup](../Tools/UnityReady/README.md). This is a source project, not a compiled Unity player. |
| Edit the fleet | [Blender studios](../Art/FittedFleet/Studio-guide.md) · [Shipyard](../Art/Shipyard/README.md) · [Fleet viewer](../Art/FittedFleet/README.md) |
| Explore the game and tests | [Architecture](../Docs/Architecture.md) · [04.5 test results](../Evidence/Release045/RESULTS.md) · [Credits and licenses](../Docs/Notices.txt) |
| Find earlier versions, art packs, source maps and additional test captures | [Project archive](https://github.com/spacecowboy02377/space-pirates/releases/tag/archive-04.5) |

The repository holds the full working source, including tests and experiments that are not part of the player. The numbered `PLAY-04-5.cmd` and `HOST-04-5.cmd` shortcuts expect a separate player extracted into `Builds/Milestones/Flight-04-5/`. In a standalone download, use `PLAY.cmd` or `HOST.cmd` directly.

The public Blender scenes use a relative folder instead of the workstation’s Documents path. Archives containing those scenes have new checksums. The Flight and Unity ZIPs are byte-for-byte copies of the original milestones. Use the release `SHA256SUMS.txt` files for downloads; historical test records describe the original local builds.
