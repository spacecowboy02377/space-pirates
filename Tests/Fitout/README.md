# Compartment checks

Run at the project root with the existing .NET 8+ SDK, Playtest npm modules, local Chrome (`GAME_BROWSER` overrides the executable), and Python with Pillow. No installs, game server, player saves, native build or shared outputs are involved.

```sh
dotnet run --project Tools/Fitout -c Release --no-restore -- Evidence/Fitout/Export/cabin.json
dotnet run --project Tests/Fitout -c Release
dotnet build Tests/Fitout/Unity -c Release
node Tests/Fitout/render.mjs --before
node Tests/Fitout/render.mjs
python -B Tests/Fitout/compare.py
```

The first step uses the exporter’s existing restore cache. Without it, replace `--no-restore` with `-p:NuGetAudit=false -p:RestoreSources=.` (no package dependencies). The compile check reads the installed Unity 2022.3 managed modules and existing HDRP references in `Tests/UnityCompile/bin/Release/netstandard2.1`. It builds **only** the shared art, `StageKit`, `Finish` and vector dependency in an isolated test project; it is not an Editor, shader, or native player test.

`FitoutChecks` compares the actual C# lists to the files consumed by Flight. It uses `World.Nearby`, `World.Seat` and `World.Walk` to check interaction positions and the tapered walk envelope against banked/yawed geometry. It also checks side codes, ladder and hatch visibility, pressure hardware, equipment clearance, per-layer material runs and conservative combined-mesh limits. The initial red checks exposed fragmented material keys, raised hardware in the weather walk envelope, obscured repair space and the original dark brass and overexposed green markers. Later checks found an intersecting lamp stand, a rope crossing its own coil and a stern watch ID hidden by the wheel.

`render.mjs` bundles the production `Ocean` stage in memory, routes browser requests to local data only and consumes real offline session captures from `Views.cs`. It draws eight high-quality frames per view using the normal walk camera and markers, without the outer HTML menus. Add view names (for example `Below Aft Rigging`) to rerun individual views. The full runs write 1920×1080 PNGs and `measurements.json`. `Before/` holds the original JSON frozen before editing; `--before` rerenders those fittings with the **same** stage as the new art. Both runs use the local hull and crew models without modifying them. `compare.py` checks paired camera conditions, landing coordinates, schema and unchanged drone parts, then crops the full frames identically for the three review sheets.

`fitout` gives merged mesh and triangle counts per layer, not total frame cost. `views` reports all submitted rendering passes for that scene, including shadows, post-processing and other assets. `medianGold` is the median red-minus-blue channel at projected rose spokes; `red`, `green` and `aft` count high-contrast samples on projected station bars. These are draw and legibility checks, not FPS claims. The production packaging step already re-exports `Compartment.cs`; the evidence JSON is never a production asset source.
