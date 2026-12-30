# CanvasWind offline verification

From `D:/space pirates`, run one copy at a time:

```sh
python -B Tests/CanvasWind/check.py
```

Add `--pixels` to remeasure the **existing** Flight screenshots in `Evidence/CanvasWind` (requires `render.json`, the 32 PNGs, Pillow and, if the clip is present, FFmpeg). This does not render new frames. For just the Flight motion, pins, sparse budget and disposal smoke test, run `node Tests/CanvasWind/flight.mjs`.

Use the installed .NET SDK and .NET 8 runtime/targeting pack, Unity 2022.3.57f1 managed assemblies, existing `Tests/UnityCompile/bin/Release/netstandard2.1` references, Node with `Playtest/node_modules` and Python with NumPy. Builds use `--no-restore`. If the test projects' `obj/project.assets.json` files are missing, restore only those projects from disk first:

```sh
dotnet restore Tests/CanvasWind/Check.csproj --source Tests/CanvasWind
dotnet restore Tests/CanvasWind/Playback/Playback.csproj --source Tests/CanvasWind/Playback
```

The runner stops on failure. `Check` produces clean SCF2 poses; `mesh.py` checks boundaries, battens, aim faces, paired skins and silhouettes; `parity.mjs` compares reflected GLB positions and normals. `Playback` records managed cuts, sparse packets, stalls, LOD and repairs; `sparse.mjs` replays the trace against Flight. Inputs are `Unity/Assets/Resources/Fleet/*.bytes`, `Art/Shipyard/Web/*.glb` and `Art/Anchors/fleet.json`. Traces stay in `Tests/CanvasWind/obj`; reports go to `Evidence/CanvasWind` (`managed`, `mesh`, `parity`, `playback`, `sparse` and optionally `pixels` JSON).

This exercises managed code with recorded Unity mesh operations and Three.js geometry without a renderer. It does not verify native rendering, current client wiring or a player build.