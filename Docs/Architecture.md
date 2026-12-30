# Engineering layout

**One simulation, two clients.** `Simulation` and `Session` under `Unity/Assets/Scripts` contain the shared C# 9 rules and controls. `Playtest/Host/Cutthroats.csproj` links them directly. Its default `DIRECT` build also links `Network` except the Unity microphone adapter.

| Boundary | Owner |
| --- | --- |
| Unity HDRP | `Unity/Assets/Editor/BuildGame.cs` prepares the Orbit scene. `Client/Flight.cs` drives input, camera and HUD; `Rendering` owns HDRP setup/materials, `Art` visual assembly and `Resources` runtime assets. |
| Flight | `Playtest/Host` uses Kestrel to serve `Flight` on loopback. A `Bridge` per local `/flight` WebSocket connects JSON controls/views and binary voice to C#. `Playtest/src` is a bundled Three.js WebGL 2 view, not a Unity export or video stream. No CDN. |
| Private match | `Session/Direct.cs` uses `Network/Wire.cs` on a separate TCP socket (default 28777). The crew code gates access; it **does not encrypt traffic**. Use a trusted host and LAN/VPN; no public backend or matchmaking. Voice is host-routed within 54 m, with both hands in the market or both outside it, not limited to allies. |

## Host clock: 30 Hz simulation, 10 Hz snapshots

- Solo is a host too. `World.Act` (`Simulation/Navigation.cs`) validates commands as they arrive; several can run in one frame. Only host `GameSession.Tick` advances `World.Step` (`Fleet.cs`): increment `frame`, run automated watches every sixth tick, then motion, swept ballistics, life support/repairs, extraction and cleanup. `Dt = 1/30 s`; use the frame clock for deadlines, not render time.
- Unity accumulates unscaled elapsed time; Flight's `Bridge.Serve` measures elapsed time with a stopwatch, not by counting 10 ms timer wakes. Both process up to eight ticks per pump and carry the remainder, including backlog. The Unity presentation clamp does not discard match time. Options pause only solo.
- After the initial snapshot the host sends a full compressed world every third tick (10 Hz) to seated peers. `Codec` uses DEFLATE and public-field JSON (`JsonUtility` / `System.Text.Json`; exclude `[NonSerialized]`). Guests replace their copy, ignore older frames and never step it. Browser views are separately coalesced; a WebSocket update is not a simulation tick or a multiplayer snapshot.

## Protocol 4: admission, authority and seats

**Use the same build at both ends.** `Session/Codec.cs` stamps `Passage.ForHello()` on send; a missing protocol decodes as zero. `GameSession.WelcomePeer` rejects absent or mismatched versions **before** allocating a hand, launching a hull or consuming a resume ticket. `Accepted` carries `Welcome.protocol`, hand ID and a new resume key, then comes `Frame`. The guest checks the version before adopting the ID/key or accepting frames and voice. `Direct` closes an incompatible welcome, but an older host may already have allocated a berth and may ignore station checks. Do not mix versions.

- `join = -1` enlists on the playing host’s ship, a positive ID requests that HUD #, `0` launches a rival captain. Limits: 31 guests plus a playing host, or 32 guests in a stand-alone match. Up to 12 hulls including rescue reservations, 3–12 starting berths per ship including bots. A disconnect can leave a relief bot and a 90-second reservation (through tick +2700). Resume can reclaim the hand, not necessarily its former rank. No host migration.
- **Stand-alone:** `Playtest/Host/Harbour.cs` starts `GameSession.BeginHarbour` before any HTTP, save or UI setup. `Hosting && Id == 0` means no player on the authority. One loopback or private IPv4 listener; `Wire.Listen` binds that specific interface. Existing reservations are tried before rejecting the default host berth. The first successful launch seeds the world. A stopwatch drives 30 Hz with eight ticks per pump and preserved debt; no debt accrues before spawn. The simulation runs empty through the last hold and clears the world and seats on the next tick. Enter terminates the operator process. No persistent service.
- The host maps each peer to a hand; the sender cannot nominate the actor. Hosting is not captaincy. Ranks 0/1/2 are deckhand/officer/captain. `Hand.ship` is home, `aboard` is a boarded hull or zero, `World.On(hand)` is physical location. Steering requires a living captain at the helm of a sailing, undocked ship. Guest `Input` success means sent, not accepted: use `Denied` and authoritative state.
- **Movement:** the guest stamps `move` with `n = ship`, `m = aboard`, `k = (rank << 1) | helmBit`. The host drops stale tagged motion. Neutral releases and untagged moves bypass this filter, not `World.Act`. Axes expire after 12 ticks; throttle persists.
- **Station actions:** `Instruments.Do` attaches `Order.at` to guest station changes and contextual actions. A populated `StationCheck` must match ship, boarded hull, dock state, room, slot and `stationRevision` at execution, with snapshot age 0–9 ticks inclusive. Reoccupying the same seat invalidates old input. A follow-up may target the pending revision using the original frame; never replay it against a fallback seat. Confirmation may arrive later. These are preconditions, not permissions.
- **Readiness:** `Ship.postReady` holds absolute tick deadlines for eight gun and four lookout mounts. `PostDelay` uses the greater of mount time remaining and personal recovery; changing operator cannot clear a reload. Helm uses `special` separately. A full shot pool is a separate global limit. `World.AtShotLimit` drives both firing and the Fire limit readout.

## Shared HUD and fleet orders

`Instruments.Press` routes keys; `View`, `Panels` and `Telemetry` supply rows and readouts to Unity `CanvasHud` and Flight `hud.js`. Use the latest `secondaryKey` for F (e.g. helm volley, gun ammunition, lookout mark); pending stations have their own keys. Resolve opaque IDs, never row positions or names: `#` ship, `P` human, `B` bot (negative hand ID). Lists can reorder between snapshots.

1. **Tab / Chart** sets `target:<id>`. **J / Crew** (`tab:5`) shows terms, nominees and fleet actions. Accept surrendered crew only if berths including returnees fit the 12 limit; otherwise claim the bounty or withdraw.
2. For a prize, its `grantor` captain selects a living, loyal subordinate on their ship with `pick:<hand>`. The row binds **both** IDs as `appoint:<hand>:<prize>`; the wire order reverses them (`n` prize, `m` hand). `Simulation/Prize.cs` rechecks eligibility and excludes rescue hulls. The new ship joins the captain's faction and initially follows the appointing ship, not necessarily the flagship.
3. `leader` is allegiance, `order` the fleet directive, `nav` the active course. The flagship's `command:<escort>` uses the Chart lock (ship, ore or port `-1`); targeting that escort recalls it to the flagship. An active directive blocks manual steering, course and brake. `release:<escort>` sends destination `0`, clearing order and course **without** breaking allegiance. `break` deserts with a 20% power penalty until victory. Gun `focus` is separate.

## Solo ledger, not a checkpoint

`Session/SoloSlot.cs` holds an exclusive `.lock` per design (`Captain-02.json`, etc.) across a solo voyage. Raid and Free sail share that design's ledger; private matches do not use it. Flight defaults to `Saves` beside the executable (`--saves` overrides); Unity uses `Application.persistentDataPath/Saves`.

`SaveAtPort` banks changes, including trades, only while docked with matching hand, ship and design. `Ledger` stores credits, kit/blade/gun, plates/rig/level, crawl and contract **type**. Cargo, contract progress, position, combat, fleet and voyage log are not restored. `VoyageFile` validates, flushes a temporary file and replaces the primary, retaining a valid `.bak` (seeded on first save). Recover from a valid backup; fail closed if neither existing copy is usable. Only true absence of both permits legacy Unity preference import; keep the original preferences.

## Coordinates, art and rendering

- **Simulation:** metres, seconds, m/s; local +X starboard, +Y radial up, +Z bow. `Orbit.Point` angles are radians. Projected tangents and bounded radial motion model sailing, not Kepler orbits. Earth radius 965 m; cloud/haze radii 973/992 m. The 1060–1590 m sailing band, nominal 1250 m and port at 1250 + 62 m are distances **from Earth's centre**, not surface altitudes. Moon radius 227 m, orbital radius 2850 m. Keep the smoothed camera outside the haze.
- **Geometry:** Flight reflects simulation positions and directions once, `(-x, y, z)`; Web GLBs are already converted. `Art/Anchors/fleet.json` feeds `Tools/Anchors/combat.py` → `Simulation/CombatGeometry.cs`. Distinguish seat, muzzle, aim point and actual impact. Decode packed curtain coordinates from mm to m; map breaches to intact rest triangles before flutter at each LOD. Switching Unity `Fleet`/`FleetLOD` resources or Flight near/far GLBs must not change hit tests.
- **Inputs:** `Art/Locked` holds immutable studies and checksums; normal builds never rerun the artist's `Tools/lock_art.py`. `Art/Fitout` exports `Compartment.Layout()`. Import colour maps as sRGB, `_N` as linear tangent normals (+Y), `_M` as linear RGBA metallic/AO/detail/smoothness. Web packs AO/roughness/metallic, with roughness = 1 − smoothness. Cloud alpha is coverage.
- **Lighting:** Flight uses `Sky.hdr`; HDRP `LightRig` pairs the reprojected `SkyFlight.hdr` with its own yaw and key intensity, falling back to the original panorama and its settings together. Keep the bright direction aligned with `_SolarSunward`. Do not mutate shared materials returned by `Finish.Get`. `CabinLamp.Bank` in `Session/Instruments.cs` derives four lamps from the occupied ship’s open breaches, not the viewer’s own hull. `Client/CabinLighting.cs` and `Playtest/src/stage.js` reuse their lights, flipping X only in Flight. The lamps are presentation, not new wire state.
- **Planet shadow:** Flight’s `eclipse.js` attenuates direct sunlight per fragment. `StageKit` uses a shadow-only silhouette in HDRP, oriented from `LightRig`. This is a visual eclipse, not a change in wind, energy or damage. The ten amber rail lights identify the deck independently of the four breach lamps.
- **Occupied deck:** `Gallery.cs` and `gallery.js` switch only the viewer’s occupied stern to open geometry, restoring it on a ship change, room change or teardown. Preserve the original mesh and crest on other instances. Check batch indices against `Art/Shipyard/cutaway.py --check` whenever changing a stern. The cyan self marker and gold opponent corners are HUD elements; the server still chooses the target.
- **Quality:** Lean / High / Cinema are not identical pipelines. HDRP Lean drops opaque SSR and contact shadows but retains TAA, motion vectors, AO, bloom and ACES; camera motion blur is off. Flight High/Cinema with `EXT_color_buffer_float` use depth-tested rigid velocities, depth-reprojected history, jitter-corrected shutter taps, highlight diffusion and ACES. Lean or missing float support skips that custom pass. Flight results are not native GPU evidence.

## Reproduction

Run from the full project root. Keep test outputs under `Evidence`.

- **Unity:** `Unity/ProjectSettings/ProjectVersion.txt` pins 2022.3.57f1 (match Windows x64 Mono support); `Unity/Packages/manifest.json` pins HDRP 14.0.11, Burst 1.8.19 and Mathematics 1.2.6. `Tools/Build-Unity.cmd` uses `UNITY_EDITOR` or the standard pinned path. Confirm the version in Hub, not just the folder name. Close other instances first. `dotnet build Tests/UnityCompile -c Release -p:Full=true` checks managed APIs against local editor/cache files (`Managed` in `Player.csproj`, `UnityData` and `Upm` in `References/Directory.Build.props`). Do not redistribute editor assemblies. This cannot validate Unity import, callbacks, shaders or a player run.
- **Flight:** target `net8.0`, Node 18+ and locked dependencies (Three.js 0.174.0). `Tools/Build-Flight.cmd` uses `npm ci` if Three is missing and publishes self-contained win-x64; players need neither SDK nor Node. **Version trap:** npm/lock `0.1.0` and host project `0.2.0` are package metadata, not compatibility checks. `flight-build.json` identifies the site, not the host. Rebuild and ship both together. `Tools/Regression/global.json` selects a stable .NET 8 SDK for that directory, not a root publish pin.
- **Checks:** `python -B Tools/Regression/run.py` for fast rules, `--pvp` for authority and station races, `python -B Tests/VersionGate/run.py` for admission and `python -B Tests/FrameTime/run.py` for clock boundaries. `python -B Tools/check_rules.py --network` adds real network checks. Use `python -B Tools/Rendering/verify.py --project`, `python -B Tools/Rendering/check_surfaces.py` and `python -B Tools/Rendering/check_shaders.py` for local assemblies, inputs and shader passes. `python -B -m unittest discover -s Tests/Packaging` checks packaging. `Tools/package.py` rejects UI-only or debug resource bundles.

### Disposable Flight QA

Use a fresh stage name, port and empty save folder. Isolate intermediate build files too: a normal restore can replace the release runtime inventory in `Playtest/Host/obj/project.assets.json`.

```sh
node Playtest/build.mjs --stage=E
dotnet build Playtest/Host -c Release --artifacts-path Evidence/Builds/Obj-E -o Evidence/Builds/Stage-E
dotnet Evidence/Builds/Stage-E/SolarCutthroats.dll --no-browser --port 39177 --saves Evidence/QA/Fresh-E --site Evidence/Builds/Stage-E/Flight
```

`node --test Playtest/qa/stage-paths.test.mjs` checks isolation. `node Playtest/qa/watch.mjs http://127.0.0.1:39177/` samples an instrumented client from source; other browser QA targets the built site.

Use **only a disposable test instance** for the following commands. Some make purchases. Confirm the URL printed by the isolated server, substitute its exact port below and use a fresh save directory per economy run. Run one browser test at a time.

```sh
node Playtest/qa/menu.mjs http://127.0.0.1:39177/
node Playtest/qa/voyage.mjs wide http://127.0.0.1:39177/
node Playtest/qa/prize.mjs all http://127.0.0.1:39177/
node Playtest/qa/fleet.mjs http://127.0.0.1:39177/
node Playtest/qa/private.mjs http://127.0.0.1:39177/
node Playtest/qa/screen.mjs http://127.0.0.1:39177/ --focus --strict
python -B Tests/Flight/loopback.py http://127.0.0.1:39177
```

- **Ledger:** `node Playtest/qa/swap-contract.mjs http://127.0.0.1:39177/ --disposable` requires empty test saves. It signs a prize in Raid, replaces it with gold in Free sail and checks the wallet back in Raid.
- **Crew:** The strict `screen.mjs` command above covers lookout marks, re-arm and a boarding duel with gunnery open. `node Tests/DuelFrame/fit.mjs` checks seven viewport shapes. `Tests/PrizeAudit` exercises succession, rescue and repeated captures.
- **Network:** the private test uses three isolated clients and synthetic mic input. `dotnet run --project Tests/Wire -c Release` checks transport separately.
- **Rendering:** `node Playtest/qa/optics.mjs` checks GPU velocity under opposite translations, camera tracking, occlusion, jitter and a long frame. Browser tests use Chrome or `GAME_BROWSER`; `python Tests/Assets/check.py` needs Pillow, the loopback probe needs Python websockets.

### Before cutting a release

- Run `python -B Tools/Regression/run.py --deep --world-soak`, `node Tests/RadioWatch/run.mjs` and `python -B Tests/FrameTime/run.py`. These cover the authoritative rules, synthetic voice and clock boundaries independently of frame rate. For live socket turnover use `dotnet run --project Tests/Flotilla -c Release`.
- Rebuild fitted crests with `python -B Tools/Heraldry/compile.py` after art changes, then use `--check` on that command. Run `python -B Tests/SailTarget/check.py` for near/far tears and `python -B Tests/CanvasWind/check.py` for moving curtains. Use `Tests/FleetPerf/README.md` for paired fleet measurements. Compare the same client and quality with only the distance switch changed. Triangle savings do not imply lower frame times.
- Run `Tools/Build-Flight.cmd` immediately before `python -B Tools/package.py both` with no intervening host restore/build. Check both win-x64 runtime packs against `Docs/Notices.txt` (8.0.34); installed SDKs and reference packs do not establish what shipped. Verify a clean extraction with `CHECK.cmd /here`, then launch that copy with `PLAY.cmd --no-browser --port 39176 --saves Saves-Test` from its own root on an unused port. Never repack a playtested folder. Test purchase, close, relaunch and replay on the extracted copy.
- With a licensed editor in the full workspace, use `Tools/UnityReady/READY.cmd --build`. The separate opt-in `python -B Tools/PlayerSmoke/run.py --solar-player-smoke` exercises a disposable native probe; `python -B Tests/PlayerSmoke/check.py` is offline only. Neither Flight performance nor the managed compile is a native GPU result.
