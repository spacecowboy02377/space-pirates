# The Mourner · Secondhand Ghost (24)

`Ghost-24.patch` is the entire authoring change. It adds `Art/Shipyard/prow_relief.py` and inserts only `from prow_relief import chase` / `chase(y)` after the five-tooth loop in the Ghost branch of `Art/Shipyard/carving.py` (same indentation as `for i in range(5)`). No runtime source, crest, material, texture input, other design or collision change.

## Integrate in a fresh private staging copy only

Unpack this small kit outside the project. From the root of a **new disposable copy** containing the Shipyard and ShipLOD authoring files, run in Git Bash, substituting the actual path of the patch. Ensure generated output paths are empty first. The builders write complete resources; never run this sequence against a shared tree or a preserved milestone.

```bash
git apply --no-index --check --whitespace=error 'path/to/Ghost-24.patch'
git apply --no-index 'path/to/Ghost-24.patch'
python -B Art/Shipyard/build.py 24
python -B Tools/ShipLOD/build.py 24
```

If parallel work touched the same file, take the new module and just the two-line hook at that anchor. **Merge sources, not prebuilt binaries.** Combine the other workers' authoring changes before generating final assets. Do not copy back the private `carving.py`, private one-design metrics or controls.

| Generated file | Runtime destination in the new build |
| --- | --- |
| `Art/Shipyard/Web/24.glb` | Flight `hull/24.glb` |
| `Unity/Assets/Resources/Fleet/24.bytes` | Unity `Resources/Fleet/24.bytes` |
| `Art/ShipLOD/Web/24.glb` | Flight `hull/lod/24.glb` |
| `Art/ShipLOD/Fleet/24.bytes` | Unity `Resources/FleetLOD/24.bytes` via ShipLOD staging |

In the complete, new integration tree rerun `python -B Tests/ShipLOD/proof.py` on all four pairs before `python -B Tools/ShipLOD/Stage.py`, then verify `python -B Tools/ShipLOD/Stage.py --check`, `python -B Tools/Anchors/export.py --check` and the delivery, damage, helm, sight and gun tests on the **combined** build. Recompute the build's catalog and manifests. Keep historical records intact. `Art/Heraldry/24/test_fit.py:69` locks the original near GLB digest. Its historical hash test must stay with the original milestone; add the separately reviewed final build digest to the new build's provenance instead of weakening the lock. All three geometry-specific tests for the original stern casting were exercised separately. No change needed to `Tools/Heraldry`, `Art/Locked`, simulation or material libraries.

For rollback discard the new staging copy, or revert the source patch in a clean staging copy and rebuild. Forward and reverse dry-run were verified. Builds from the packaged additions reproduce both tested pairs exactly in isolation; hashes and test evidence are in `D:/space pirates/Evidence/ProwRelief/installCheck/install.json` and `D:/space pirates/Evidence/ProwRelief/tryD/`. Those hashes describe the isolated patch, not other concurrent work.
