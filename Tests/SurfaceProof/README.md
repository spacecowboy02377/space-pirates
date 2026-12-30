# SurfaceProof — private 04.3 replay

From `D:/space pirates`, with the project's installed Python (NumPy and Pillow), Node/Three, .NET, Git and cached Unity/HDRP/FXC references:

```text
python -B Tests/SurfaceProof/run.py
python -B Tests/SurfaceProof/contracts.py
```

The first command runs the unmodified `python -B Tests/SurfaceMatch/check.py --live` in a throwaway **copy** under `Evidence/SurfaceProof/`, then reuses its `managed.probe`, real Three loader, map sampling, pose and CPU shader checks. No editor, graphics device, network fetch, historical Flight patch or deployment. `provenance.json` records the snapshot and 04.3 cross-checks. Do not use `-O`.

- `measure.py` pairs SCF2/HBR1 with real GLB faces, extends the sample set, and uses the existing harness for actual material and texel assertions. `bounds.py` checks the rest of the indexed fleet and verifies the fitted casting texture strengths and payloads. `observe.mjs` observes the existing Three uniforms. `fxcontrol.py` adds eight unchanged VFX controls to a generated recorder boundary and selects the new fitting-only method in the private arm. The original `--live` command does not use this adapter. `assignments.py` instruments the disposable NativeLifetime renderer recorder, not the production materials.
- `seam.diff` is the geometry proposal. The wrapper rebuilds stock controls, applies it only to the copied exporter, rebuilds both formats, copies changed SCF2 to the private Unity resource mirror, regenerates CPU metrics and fitted hulls, and repeats the existing gates. Applying source alone would not update existing assets.
- `emission.diff` is separate, for measured material-input parity, not an art retune. The supplemental `contracts.py` first runs the stock PoseRig comparisons for the three Harbor actors, then exercises the geometry suites with *generated* API-compatible stand-ins; `standin-boundaries.diff` documents the two extra methods. This does not change the original tests or make their unextended doubles compatible.
- `station-allocation.diff` isolates a different issue in the station allocation gate. It is not required by either material change.

This is a red/green reproduction of specific 04.3 inputs, not a generic post-integration CI check. Expected failures in `commands.log` are checked: current extended proof (exit 3), stock StationArt allocation (exit 1) and unextended LodLoad double after the optional emission patch (exit 1). Unexpected failures abort. See [the findings](../../Evidence/SurfaceProof/Report.md) and `summary.json` for scope and caveats.
