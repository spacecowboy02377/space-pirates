# Solar Cutthroats · Shipyard

Open `D:/space pirates/Art/Shipyard/Renders/Fleet.jpg` for the comparison; `Renders/NN_plate.jpg` pairs each ship with its bow, stern and overhead view. The transparent beauty, profile, bow, deck and stern PNGs are Cycles renders of the exported GLBs. `Source/NN.blend` contains the actual editable mesh objects, packed paint maps and a separate studio collection with lights and five cameras. The Python files here are the parametric source; no online modelling service, generated-image proxy or paid plugin is involved.

| Design | Ship | Batches | Triangles | Curtain renderers | Identification |
|---|---|---:|---:|---:|---|
| 02 | Keelwing | 46 | 145,854 | 8 | Pearl hull, turquoise square canvas, four under-hull solar wings, pointed windows |
| 05 | Silk Knife | 43 | 130,980 | 4 | Inlaid reverse curl, pink-to-blue circuit lateens, paired banks of keel capacitors |
| 10 | Shearwater | 41 | 157,740 | 2 | Three forged cutter blades, torn orange canvas, double battery, stepped quarter galleries |
| 24 | Secondhand Ghost | 45 | 167,202 | 6 | Crimson galleon, disintegrating violet panels, pixel skull, two flush three-slat drive apertures |

`catalog.json` reports measured vertex counts, full Unity-space bounds, resource sizes, batches by damage root and exact curtain names. Counts are the mesh batches, not an estimate of engine-dependent additional shadow/depth passes.

## Scene contract

- The hull is 40 m between z = −20 and +20 before bowsprits, cutter blades, galleries and propulsion. Main deck y = 2. The planked deck is flat; the mast steps and the helm leave port and starboard paths. Keels are around y = −4.5; Keelwing's solar fins hang lower. Treat this as render geometry, not a collision mesh.
- `Bow`, `Hull`, `Stern`, `Keel`, `Drive`, `ForeSail`, `AftSail` are the seven direct children at the ship origin. The structural break stations are z = ±7. Hardware can overlap the break planes. Primary drives live under `Drive`, trim jets under `Bow` / `Stern`. The drives include emissive faces, not long exhaust plumes. There are no gameplay scripts, lights, colliders or VFX in either runtime asset.
- Each `Curtain_*` has its own renderer, mesh, 0–1 UV0 and tangents. The two sides have opposing winding and matching UVs: use normal back-face culling, not a double-sided material. `Colours_*` are flags, not damage surfaces. Use per-renderer property blocks for holes, or clone materials before changing them; batches and materials are shared between instances.

## Unity 2022.3

`D:/space pirates/Unity/Assets/Scripts/Art/FleetMesh.cs` exposes `public static GameObject Solar.FleetMesh.Create(int design)` for `2`, `5`, `10`, `24`. Call it on the main thread. It constructs new transforms/renderers and caches the decoded mesh/material assets per design. Its only project-side dependency is the supplied `Solar.Finish.Get(string key, Color tint, float metallic, float smoothness, Color emission)`. Tints and emission are sRGB; keys are `metal`, `wood`, `gold`, `cloth`, `glass`. Painted materials clone the finish and bind their sRGB mipmapped PNG to each available `_BaseColorMap`, `_BaseMap`, `_MainTex` property. Meshes stay CPU-readable. Invalid designs throw `ArgumentOutOfRangeException`.

```csharp
GameObject ship = Solar.FleetMesh.Create(24);
Transform sails = ship.transform.Find("AftSail");
Transform skull = sails.Find("Curtain_PixelSkull");
```

`D:/space pirates/Unity/Assets/Resources/Fleet/{02,05,10,24}.bytes` are self-contained TextAssets. `SCF2` stores little-endian Int32 design/material-count/batch-count; each material has a short ASCII key, 8 singles (RGB, metallic, smoothness, emission RGB), Int32 PNG length and PNG bytes. Batches store byte group and material indices, short ASCII name, Int32 vertex and index counts, interleaved Float32 position3/normal3/tangent4/UV2 and triangle indices (UInt16 if fewer than 65,536 vertices, otherwise UInt32). All names are shorter than 128 bytes and use a single-byte length prefix.

## Web / Three.js

Use `GLTFLoader` on `D:/space pirates/Art/Shipyard/Web/{02,05,10,24}.glb` through the client's normal asset server. No Draco, KTX2, meshopt or external texture files. Use the returned `gltf.scene` directly, `scene.getObjectByName('ForeSail')` for a group and `node.isMesh && node.name.startsWith('Curtain')` for cloth. Standard PBR materials include the finish key as `material.userData.finish`, with emissive maps/strength where applicable. Use environment + direct light for the metals. No pitch or 180° yaw correction is needed.

Both runtimes are **+Y up, +Z bow, metres**. Unity +X is starboard. glTF is right-handed, so a matching position in Three.js is `(-unity.x, unity.y, unity.z)`. The exporter mirrors X and reverses triangle order. It flips UV V to account for glTF's upper-left origin; `glTF.uv.y = 1 - Unity.uv.y` for matching damage coordinates. The tangent basis accounts for both flips. Blender imports the bow along −Y with +Z up.

## Edit, regenerate and verify

Python 3 with Pillow and NumPy, Blender 5.2 background mode. `forge.py` contains the surface, tube and tangent tools. `hull.py` contains vessel offsets, sweep, deck, port and thruster patterns. `carving.py` and `quarter.py` define figureheads, spear blades and galleries. `rig.py` defines the sail plans/topology and capstan lines. `paint.py` paints the solar cells, textile, seams, insignia and pixel faults. `exchange.py` writes both formats from the same vertex arrays. Change these sources for synchronized exports. `Paint/` and the packed Blender images are outputs, so save hand edits separately before regeneration. `studio.py` replaces the exported Blender scenes: use Save As before manual Blender work.

Example Git Bash commands, launched from `D:/space pirates/Art/Shipyard`:

```bash
export TEMP='D:/space pirates/Art/Shipyard' TMP='D:/space pirates/Art/Shipyard'
python -B 'D:/space pirates/Art/Shipyard/build.py'
'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe' -b --factory-startup --disable-autoexec --python-exit-code 1 --python 'D:/space pirates/Art/Shipyard/audit_cloth.py'
'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe' -b --factory-startup --disable-autoexec --python-exit-code 1 --python 'D:/space pirates/Art/Shipyard/studio.py'
'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe' -b --factory-startup --disable-autoexec --python-exit-code 1 --python 'D:/space pirates/Art/Shipyard/check_source.py'
python -B 'D:/space pirates/Art/Shipyard/proof.py'
python -B -m unittest discover -s 'D:/space pirates/Art/Shipyard' -v
python -B 'D:/space pirates/Art/Shipyard/check_loader.py'
```

`build.py 5 10` builds only those numbers; `studio.py -- 5 10` selects them in Blender. `audit_cloth.py` checks distinct curtain meshes against each other using Blender BVHs and checks the central canvas for intersecting iron stays, excluding intentional wing spars. `check_source.py` reopens each saved scene and compares the vertex positions, hierarchy and face counts to the corresponding Unity payload. `check_loader.py` compiles the unchanged production C# source with the installed Roslyn SDK and recording Unity API doubles from `Tests/LoaderContract.cs`, then decodes all four actual resources twice. This is an offline contract check, not a Unity Editor run or a validation of the project's rendering pipeline. The runtime build has no dependency on test tools. The GLBs are parsed independently and imported by Blender; browser lighting and gameplay integration remain client-side checks.
