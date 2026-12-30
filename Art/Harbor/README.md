# Harbor — Blackwake Anchorage

[Render board](Renders/Harbor.jpg) · [WebGL crew](Renders/Web-Lineup.png) · [WebGL port](Renders/Web-Port.png) · [WebGL market](Renders/Web-Market.png)

One generated mesh per key, one indexed batch per distinct finish. Positions, normals, UVs and triangles are shared by both exports, in metres, +Y up and +Z forward. Each model starts at identity. Actor origin: between boots. Port origin: centre of the equatorial collar. Market origin: centre of the walkable floor. No global scale or axis conversion is needed.

| Case-sensitive key | Dimensions X × Y × Z, m | Triangles | Batches | Features |
|---|---|---:|---:|---|
| `Captain` | 1.600 × 1.871 × 1.013 | 9,696 | 11 | Tricorn, plume, red sash, long split coat, gold epaulettes, cyan arc blade, coil-lock |
| `Officer` | 1.527 × 1.822 × 1.013 | 8,812 | 10 | Peaked cap, ivory armour, teal sash, amber blade, coil-lock |
| `Crew` | 1.497 × 1.819 × 0.964 | 7,452 | 9 | Tied pressure hood, dual filters, work plates, mint blade, no gun |
| `Port` | 97.184 × 78.530 × 107.863 | 40,512 | 12 | One annular hub, six spoke bridges and landing slips, skull gate at +Z, lantern spire, solar collectors |
| `Market` | 23.600 × 8.120 × 21.420 | 30,424 | 14 | Skylit trading hall, compass inlay, arrival lock at −Z and three merchants facing −Z |

## Runtime

- Unity: `Unity/Assets/Scripts/Art/Harbor.cs` exposes `public static GameObject Solar.Harbor.Create(string model)` on the main thread. E.g. `var port = Solar.Harbor.Create("Port");`. The returned object has a `MeshFilter` and a `MeshRenderer`; parent or move its transform as needed. It loads `Unity/Assets/Resources/Harbor/{model}.bytes` once per key, caches the mesh and `Solar.Finish.Get` materials, and releases the CPU mesh copy. Destroy instances normally; don't mutate or destroy the shared assets. Unknown keys throw `ArgumentException`.
- Web: load `Art/Harbor/Web/{model}.glb` directly via Three's `GLTFLoader`, or use `Art/Harbor/Web/Harbor.mjs`. Serve this folder over HTTP. No decoder, extension, external texture file or custom shader is required. The loader shares concurrent loads, geometries and materials, with independent transforms.

```js
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { makeHarbor } from './Web/Harbor.mjs';
const harbor = makeHarbor(new GLTFLoader()); // optional second parameter: asset folder URL
const captain = await harbor.create('Captain');
scene.add(captain);
// After all instances have been removed: await harbor.dispose();
```

Both files use identical **numeric** coordinates. When looking in +Z, Three.js' right-handed camera and Unity's left-handed camera show opposite screen left/right. Use the model-space coordinates below for interactions, not screen order. GLBs contain standard PBR tints, metallic, roughness and emissive colours. `material.userData.finish` exposes the matching surface family. Unity receives sRGB inputs and adds the project's surface maps through `Finish.Get`; the Web exports don't bake Unity maps. Provide environment or directional lighting; bloom, coloured fill lights and sky are scene choices, not dependencies. The studio floor and lights in `proof.py` are not part of the models.

## Market integration

| Locale | Vendor base | Design |
|---|---|---|
| Ship upgrades | `(-7, 0, 6)` | Cyan engine shop, turbine pair, projected sailship, goggled mechanic |
| Personal upgrades | `(0, 0, 6)` | Pink striped outfitter, helmet mounts and crossed blades, antennaed fitter |
| Quests | `(7, 0, 6)` | Amber chart merchant, compass, contracts, bounty cards, chest, monocular clerk |

The continuous deck is at Y=0 under X −10…10, Z −9…9, with shallow decorative inlay. Use a flat floor collider. The clear approach aisle extends through Z=5, matching `World.Walk`; the three counters and props occupy the service strip beyond it. Use the aisle rather than walking players through the desks. Windows and roof apertures show the host sky. All merchants, outfits, helmets and weapons are static, integrated into their model's batches, not rigged or addressable as separate transforms. No gameplay scripts, labels, colliders or UI are added.

## Rebuild and checks

Run from `D:/space pirates/Art/Harbor` in Git Bash. The geometry generators require NumPy; verification also uses Pillow. No paid generation service or Unity launch is involved.

```bash
python -B raiders.py && python -B anchorage.py && python -B market.py
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python-exit-code 1 -P proof.py -- Lineup Captain Officer Crew Stern Port Approach Keel Top Market Atrium Shipwright Outfitters Brokerage Lock
node Testing/webcheck.mjs
python -B verify.py
C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo '/out:Testing\LoaderCheck.exe' 'Testing\LoaderCheck.cs' '..\..\Unity\Assets\Scripts\Art\Harbor.cs'
./Testing/LoaderCheck.exe Captain Officer Crew Port Market
```

The web check uses the project's `Playtest/node_modules` Three.js and Playwright Core, and Chrome (`CHROME_BIN` override). It routes local files in-memory, requests two instances per key, checks asset reuse, actual WebGL draw/triangle counts, disposal, and writes `Renders/Web-*.png`. The C# fixture compiles the real reader against a small Unity API test double and consumes the real Resources files. This checks the reader, index offsets, malformed input and caching, not Unity/HDRP rendering. `verify.py` compares the two streams for exact mesh parity, colours, UV validity, normals, winding, no coincident triangles, bounds, sockets and aisle clearance.

**HBR1** (little endian): ASCII `HBR1`, uint32 batch count. Each batch: uint32 finish index (`metal`, `gold`, `wood`, `cloth`, `glass`), 8 float32s (sRGB tint RGB, metallic, smoothness, sRGB emission RGB), uint32 vertex count, uint32 index count, float32 `[x,y,z,nx,ny,nz,u,v]` per vertex, then uint16 local triangle indices. Unity sets a base vertex for each submesh, keeping indices 16-bit even when the combined model exceeds 65,535 vertices. `forge.py` is the shared geometry and export implementation.
