# Fleet wakes

`Art/Anchors/fleet.json` is the source of truth. Flight Test bundles it via esbuild. `python -B Tools/Wakes/bake.py` projects just its two main and four trim outlets per hull into the marked section of `Unity/Assets/Scripts/Client/IonWake.cs`. Run it after a mesh/anchor revision, not at game startup. `--check` is read-only. Neither renderer edits a shared material, texture, or ship mesh.

The effects live under `Drive`, `Bow`, and `Stern` in rest-local metres. Flight Test mirrors X for both positions and directions. Each bell emits at the lip using its luminous core radius. Each Ghost bank uses three measured flat faces and feathered transparent sheets in a single draw. The trim pulses start beyond the actual nozzle tip or iris guards. Signed yaw and pitch mix using the measured torque signs; opposing inputs cancel on a given outlet. A 0.04 dead zone rejects residual steering. Only undocked sailing ships drive these effects. Throttle does not fire the side vents.

## Offline reproduction

Run from the project root, with the existing Playtest dependencies, Chrome, Python/NumPy/Pillow, .NET and the installed Unity 2022.3.57f1 managed modules. `GAME_BROWSER` overrides the local Chrome executable. No client publish, server launch, external requests, Unity editor or saves are involved.

```bash
python -B Tools/Anchors/export.py --check
python -B Tools/Wakes/bake.py --check
node Tests/Wakes/flight.mjs
dotnet build Tests/UnityCompile -c Release -p:Full=true --no-restore
dotnet build Tests/Wakes -c Release
dotnet Tests/Wakes/bin/Release/net8.0/UnityCheck.dll Art/Anchors/fleet.json Tests/Wakes/obj/helm.jsonl
node Tests/Wakes/render.mjs
python -B Tests/Wakes/pixels.py
# Optional motion proof (requires FFmpeg on PATH):
node Tests/Wakes/render.mjs --clip Tests/Wakes/obj/helm.jsonl
```

`flight.mjs` ray-tests all outlets with the installed Three.js loader and actual GLBs, skipping image decoding only in Node. `render.mjs` bundles the actual Shipyard, Vessel, Orrery and Optics in memory and serves local assets via Playwright request interception. Its 1440×810 stills go to `Evidence/Wakes`; pass shot names such as `24-quarter 24-transom` to limit the run. `pixels.py` checks all six violet slits plus port bow steering reversal and pulse modulation on the framebuffers. The optional clip replays real `World.Act`/`Step` steering, lift and throttle samples at 30 Hz; it compares the WebGL meshes' length, opacity and gain to the Unity managed mixer on every frame. The clip is a Flight Test capture, not a Unity GPU test. Shader import, final variant retention and camera exposure still require a native Unity run.
