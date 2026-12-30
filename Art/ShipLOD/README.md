# Distant fleet • 80–170 px

`Fleet/NN.bytes` (SCF2) and `Web/NN.glb` (self-contained glTF 2) are alternate encodings of the same LOD. Pick one per client. Near assets and runtime code are untouched.

## Integration

1. Stage `Fleet/*.bytes` under `Resources/FleetLOD/` in the Unity build. Reuse `FleetMesh.Load` with path `FleetLOD/NN` and cache by **(design, tier)**, not just design. The header still uses design 2, 5, 10 or 24. For the flight client, stage `Web/*.glb` as `hull/lod/NN.glb`; load via `GLTFLoader` under a separate key, e.g. `lod/02`, through the ordinary finish pass. Keep embedded base maps. No import plugin or transform correction.
2. Keep the simulation ship, wake and damage state. Toggle renderer sets under the same seven named pivots: `Bow`, `Hull`, `Stern`, `Keel`, `Drive`, `ForeSail`, `AftSail`. Both versions use the near origin, metres, +Y up and +Z bow; Web already mirrors X and flips UV V. Reuse the original wake anchors. Do not rely on former rigid material-child names: most rigid pieces now share `*_laminate` per root. Keep the original `Curtain_*` names, normal face culling and per-instance damage parameters. Cache local puncture centers across a swap; resnapping to fewer vertices can move hits. `Colours_*` are flags.
3. Suggested hysteresis: remote ships enter far below 140 px on their longest projected dimension; restore near above 170 px. Use the near bounds in `metrics.json` for both decisions. Keep local/boarding views near. Share immutable assets per design and load near only when needed: keeping both tiers resident adds memory. No collision, authority or network changes.

## Measured on the exported files

| ID | Ship | Triangles near → far | Opaque batches near → far | Mean / min silhouette IoU |
|---|---|---:|---:|---:|
| 02 | Keelwing | 145,854 → 10,596 | 46 → 19 | 97.84% / 96.67% |
| 05 | Silk Knife | 130,980 → 10,416 | 43 → 15 | 97.34% / 96.24% |
| 10 | Shearwater | 157,740 → 10,628 | 41 → 15 | 96.85% / 95.95% |
| 24 | Secondhand Ghost | 167,202 → 11,880 | 45 → 16 | 97.19% / 95.37% |

One of each: **601,776 → 43,520 triangles**, **175 → 65 draw batches**. Mesh streams: 27,378,960 → 2,331,072 bytes. Embedded map base levels at RGBA8: 34,775,040 → 3,671,040 bytes. These are payload and submission counts, not measured GPU memory, frame times or extra rendering passes. No runtime profiling was performed.

`NN_comparison.png` pairs near (left) and far (right). `metrics.json` includes hashes, bounds and all 108 orthographic CPU comparisons. The near mesh defines scale and framing for both. Nine angles per hull, 4×4 coverage samples at 170 px with area-filtered 128 and 80 px results. Silhouette IoU uses fractional pixel coverage. Mean common visible sail color error is 2.02/255 per channel; worst view 4.69/255. Proofs use neutral shading, not either client's lighting, emission or postprocessing. Fine metalwork, window glow and deck depth are simplified; projected paint replaces small relief. Important rigging, wing geometry, torn canvas, exposed blades, discrete ion faces and the Ghost's recessed six slats remain geometry.

## Reproduce from project root

Use Python with NumPy and Pillow, serially:

```text
python -B Tools/ShipLOD/build.py
python -B Tests/ShipLOD/proof.py
python -B -m unittest discover -s Tests/ShipLOD -v
```

The builder cross-checks the two near encodings, reduces actual indexed components and bakes rigid detail on CPU. It calls Shipyard's in-memory encoders only. The tests verify that every far position occurs in its original damage root, all curtain positions retain their original UVs, double-sided coverage and torn UV area survive, and both formats match. Rerun the proof after any asset change.
