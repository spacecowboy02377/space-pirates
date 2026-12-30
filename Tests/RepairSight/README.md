# RepairSight • Stage-P reproduction

[Visual findings](../../Evidence/RepairSight/report.md) · [Silk Knife inputs and HUD](../../Evidence/RepairSight/raid-zWVIBS/run.json) · [Keelwing inputs and HUD](../../Evidence/RepairSight/wing-rJfUnF/run.json)

## Offline first

From the project root, `python -B Tests/RepairSight/proof.py` checks both saved runs, decodes all frames, checks repair and exit states and rebuilds two lossless 1:1 crop sheets. Requires Pillow and standard Windows fonts. No network or game process. The filenames reference the two completed captures; a new run creates a different directory.

The HUD sampler reads visible DOM text and exact orange pixels in the rendered scope layer immediately **before** taking each screenshot. Text can include scrollable rows; check the JPEG for visibility. The HUD can advance between samples. The scope excludes the overlaid DOM and 3D particles. Frame 16 has orange bounds (661,72)–(686,99) behind the central EVA / Bow advice; frame 15 has no orange tag. Gaps are measured from the viewport centre, not the moving avatar. Use the original [17](../../Evidence/RepairSight/raid-zWVIBS/17-far-free.jpg) to compare the robot’s 15 s tag with the unnamed 67% meter for a different job.

## Optional fresh captures, separately

Only on Windows with 127.0.0.1:39491 free and the supplied Stage-P, Chrome, .NET and Playtest dependencies present:

```
node Tests/RepairSight/run.mjs
node Tests/RepairSight/run.mjs wing
```

Each starts a private loopback server with unique disposable saves and browser storage. It uses the stock Solo Raid UI, four hands, sound off, repair watch standby. No network match, microphone, state injection or forced damage. It exits to menu, closes its browser and child, checks the port and removes its disposable directory. The logs include the build hashes. Ship 05 holds position. Ship 02 ascends with E for six seconds at helm before going below. Follow the ordered `walk`/`key` events in each log; trust the local E prompt over elapsed time. W cancels R. Incoming shots and movement can change with load. The runs test navigation, not survival or balance.

`Scout/` was only for offline route selection: it steps the unchanged Stage-P simulation with ordinary orders to find likely natural hits, never connects to a client, and is not required to capture or verify. All evidence comes from the integrated player. Existing `Tests/Reach` and `Playtest/qa/damage.mjs` cover basic mechanics; this pass checks what a player can see and reach.

## Narrow implementation targets (not changed)

- `Playtest/src/stage.js:164–167`, `flight.js:144`: below-hull camera reverses lateral projection. Flip manual x once in room 7; leave W/S, routing and other stations unchanged. Recheck A approaches the screen-left leak and D approaches the right one.
- `stage.js:214–229`, `placards.js`, `Unity/Assets/Scripts/Simulation/WalkUp.cs:22–26`: anchor navigation to the clamped interaction point, not just the impact. Reserve HUD rectangles; provide an edge arrow and distance when offscreen. Prefer the local E job and count overlapping open/working hits. Keep the real scar at the strike.
- `Playtest/src/ships.js:118–129`: deck uses the outlet, helm view uses the cloth anchor, room 7 excludes non-keel marks. Show active lower-sail tools at the cloth anchor from below, with a leader to the deck socket; don't add a false E action. The robot spins/bobs in place, not along a displayed flight path.
- `Unity/Assets/Scripts/Session/Instruments.cs:48,179–187`, `Telemetry.cs:69–89`: label R with its actual first unattended target, not the local E target. Give identical [Fore curtain rows](../../Evidence/RepairSight/wing-rJfUnF/w11-fore-panel.jpg) stable suffixes and carry the same suffix onto pins, the active meter and post-deployment status. Preserve urgency and the existing escape keys.
