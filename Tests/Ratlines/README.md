# Ratlines • offline review kit

[Decision and matched renders](../../Evidence/Ratlines/Report.md) · [Patch](rig.patch) · [Receipt](../../Evidence/Ratlines/receipt.json)

The only deliverable for the ship generator is `rig.patch`. It changes `Art/Shipyard/rig.py` only. The rest of this folder is the test harness. `Evidence/Ratlines/bench` is a disposable private build; do not publish, stage to shared locations or copy its assets into a release.

## Reproduce from the original 04.4 project root

Use the local Python with NumPy and Pillow, Git, installed .NET SDK/Roslyn, Node and the existing Flight Three.js tree. No restore, server, browser, Unity launch or service required. Use `-B`, not `-O`: tests rely on assertions. Keep the approved concepts and original near and far exports available read-only.

```bash
python -B Tests/Ratlines/verify.py           # validate the supplied bench and compare the pinned mesh receipts
python -B Tests/Ratlines/verify.py --images  # also refresh the CPU plates and matched distance measurements
python -B Tests/Ratlines/verify.py --build   # private near/far bake, stage, shot traces, proofs and acceptance
```

These are alternatives. `--build` also works without a prior bench: the harness copies only the required inputs into the private evidence folder and applies the patch there. An existing bench is checked, not reset. The two `*-control.log` failures are required negative controls; the driver must finish with `Offline acceptance passed`. If the input manifest or model hashes drift, use a fresh isolated project copy with matching inputs. Do not weaken the comparison or silently substitute new baselines.

- `study.py` and `joints.py`: exported shroud cores, actual rail/platform/lanyard intersections, step adjacency, split ownership and pruned tubes.
- `trace.py`, `safety.py`, `aim.py`: local Simulation traces, swept paths, enlarged walk area, captain and sight-line checks. Only added/retired rig triangles count as the change; unchanged faces still occlude rays.
- `loader.py` / `Loader.cs` and `replay.mjs`: real C# reader against recording stand-ins, Node CPU mesh transforms, animated cloth, wreck and archived damage handoff. No renderer or game session.
- `render.py`, `paths.py`, `distance.py`, `receipt.py`: close-up and cutaway plates, repeated projections and cost limits, report-to-file hashes for both GLB and SCF2 formats.

## Incorporation by the integration owner only

1. Work in a separate approved integration copy. Check the original `rig.py` SHA-256 against `receipt.json`. From that copy only, `git apply --check Tests/Ratlines/rig.patch`, then `git apply Tests/Ratlines/rig.patch` after approval. If another change touches the same mast loop, rebase the `CHANNELS` table, `Rig.shrouds` and single call together; do not replace the entire file.
2. Combine other agents’ source changes before the release bake. For a clean attribution test, retain a matching private baseline with all other changes but no new rig; compare with the same input plus rig. The supplied verification assumes a rig-only difference. A different rail or platform shape requires re-fitting the leads and repeating exact contact, walk, launch and camera checks. Do not move anchors or alter sail pivots to hide failures.
3. In the approved integration copy, use the normal single-source sequence: `python -B Art/Shipyard/build.py`, `python -B Tools/Anchors/export.py --check`, `python -B Tools/ShipLOD/build.py`, `python -B Tests/ShipLOD/proof.py`, then the project tests and `python -B Tools/ShipLOD/Stage.py` followed by `--check`. Stop on anchor drift. Refresh editable source/Blender proofs, catalogs, and Flight packaging through their normal reviewed pipeline, not by copying private exports.
4. Recheck combined budgets, all four fitted silhouettes, moving canvas, aim and walking, broken sections and LOD transitions. Inspect temporal shimmer and real render costs on both production clients before shipping. Keep lower blocks in the correct hull section, keep upper rigging on its mast, and keep the Silk Knife channel pins in `inset` so they survive reduction.
