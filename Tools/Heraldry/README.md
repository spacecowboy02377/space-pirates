# Detachable figureheads

From the game root (Python 3.11+ and the shipyard's NumPy):

```sh
python -B Tools/Heraldry/compile.py
python -B Tools/Heraldry/compile.py --check
python -B -m unittest discover -s Tests/Heraldry -v
```

Bake once all four `Art/Heraldry/NN/NN.glb` files exist (02, 05, 10, 24). All are decoded before any output changes. Keep the generated `Unity/Assets/Resources/Heraldry/NN.bytes`, `Playtest/src/crests.js` and `Tools/Heraldry/catalog.mjs` together. The catalog starts empty for pre-art builds; the compiler switches it to a static re-export. No dynamic imports, GLB downloads, build script changes or frame callbacks. `--check` does not write. `--root PATH` targets a separate project tree for tests.

## Integration

- Unity: call `Solar.Heraldry.Attach(vessel, design)` on the `GameObject` returned by `FleetMesh.Create`. No action needed when destroying the whole vessel. For an in-place removal use `Solar.Heraldry.Detach(vessel)`.
- Flight: `import {attachCrest} from './heraldry.js';` then `this.crest = attachCrest(this.model, s.design)` after `yard.clone`. Use `this.crest.dispose()` when removing just the kit, or `detachCrest(model)`. Destroying a ship does not invalidate sibling vessels. Only use `clearCrestCache()` / `Heraldry.ClearCache()` on global teardown.
- Both paths decode on first use per design and place one renderer at the local origin under each populated `Bow` / `Stern` damage root. Each distinct finish is one submesh or draw group there. No textures, UVs, lights, physics or per-vessel mesh copies.

## Input and binary layout

Use the shipyard **web** GLB space: metres, +Y up, +Z bow. In the default scene, name mesh nodes or parent groups `Bow_*` and `Stern_*`. Use embedded, non-sparse float32 `POSITION`/`NORMAL`, u8/u16/u32 indexed triangles, opaque linear RGB/metallic/roughness factors. The compiler applies the entire node chain, inverse-transpose normals and mirrored winding before welding equal position/normal pairs. Only the Unity factory reflects X and reverses winding again. `Finish.Get` receives sRGB tint and `1 - roughness`; Flight retains the hull's Earth lighting hook without borrowing its texture maps.

`HCR1` is little-endian. After the four magic bytes and u32 design, read Bow followed by Stern. Each section has u32 vertex count and group count, then each group's five f32 factors and u32 index count. Arrays are XYZ f32 positions, normalized signed i16 normals, then u16 indices (u32 from 65,536 vertices). Pad each array to 4 bytes. The web module embeds the same bytes per design as raw DEFLATE in base64, decoded synchronously with Three's bundled fflate.

Tests create isolated fixtures, invoke the CLI, bundle the importer in memory with the local Playtest dependencies, compare against Three's GLTFLoader on all four real fleet GLBs, and run the unchanged C# factories with Roslyn and recording engine boundaries against actual fleet resources. No editor, shader validation, GPU or game build is involved.
