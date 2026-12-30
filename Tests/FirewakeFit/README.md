# Firewake · Shearwater 10

[Review the fit](../../Evidence/Fairlead/README.md) · [View the after plate](../../Art/Heraldry/10/proof.png) · [Early controls](../../Evidence/FirewakeFit/report.md)

Run from the **full workspace**. Uses the installed art environment, project Three.js modules, Python and .NET. No Unity session, installation or player profile is needed. Do not run the evidence writers over the historical checks.

```sh
python -B Tests/FirewakeFit/test_registration.py
python -B Tests/FirewakeFit/check.py
python -B Tests/FirewakeFit/trials.py
python -B Tests/FirewakeFit/check.py --classic
python -B Tests/FirewakeFit/trials.py --classic
```

- `registration.py` derives expected faces from the archived 04 GLB, not the generator's coordinates. It matches piece order, materials, topology and the transformed triangles for every one of the 96 pieces. Peak reconstruction error was under 1.75 µm at a 3 µm limit. The cutter fittings rotate; the actual blades do not. Negative controls cover a displaced part, a stray blade vertex and a swapped material.
- `check.py` runs the mesh, axis, weapon, walk and service checks. `trials.py` replays a fresh single-hull simulation. Distinguish the 28 finite ordinary segments, the wider outgoing contact tests, and the optional deliberate raking tests. The 23 current deliberate grid crossings, including four newly occupied cells, are pinned in [refit.json](refit.json), not excluded by location.
- `--classic` loads the immutable **04** casting from `Evidence/Fairlead/Original.zip` and checks the corresponding historical expectations. `--before` instead selects `Evidence/FirewakeFit/before.glb`, the earlier defective geometry. A failing clearance check there is expected. `--bench` points at the private modelling sandbox, not the released mesh. These selectors are mutually exclusive.
- `--save` on the live `check.py` and `trials.py`, and running `plan.py`, are **writers**. The plan shows the earliest fit versus the remount, with hull surfaces hidden to expose the contacts. Preserve both `Evidence/FirewakeFit/` and the labelled `Evidence/Fairlead/` receipts; use a copy for experiments. A different fit should repeat the independent angled test and all-hull safety audit before being baked for either client.
