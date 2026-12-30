# TornShadow — offline WebGL directional-shadow regression

Run from `D:/space pirates` using the installed Node, Playtest dependencies, Chrome, .NET SDK + .NET 8 reference pack/runtime and Python. The comparison sheet also uses the installed Pillow and Segoe UI fonts. No installation, server, Editor, voyage or save is involved. The isolated Chromium context is offline; the test origin is fulfilled in memory with only the test bundle and approved 04.4 staged assets. Run browsers serially.

```sh
node --no-warnings --test Tests/TornShadow/lifetime.test.mjs
node Tests/TornShadow/run.mjs --quick
# Full A/B; use new names under Evidence/TornShadow on every capture.
node Tests/TornShadow/run.mjs --baseline --name=reference1  # EXPECT exit 1: 45 failed pixel checks
node Tests/TornShadow/run.mjs --name=current1               # EXPECT exit 0: all 45 pass
python -B Tests/TornShadow/compare.py reference1 current1
```

Omitting `--name` checks the live tree without saving a capture. `--quick` renders the near 24 PixelSkull only; the managed probe still runs. Use `python -B Tests/TornShadow/compare.py` to verify the existing `frozen` / `fixed` pair without opening a browser. See [results and limitations](../../Evidence/TornShadow/report.md).

- `contacts.mjs` runs the existing SailTarget firing/repair path and unmodified managed SailDamage and CanvasWind via direct offline Roslyn. It combines the CanvasWind mesh recorder and FarTears test vectors instead of using engine assemblies. Dynamic bounds and transforms are not measured. Each WebGL trial reuses a real lookout breach and ship from this run; split mode and range changes are explicit presentation fixtures.
- `run.mjs` bundles in memory. `--baseline` substitutes only the SHA-pinned module from `Builds/Milestones/Solar-Cutthroats-04-4-developer.zip`, leaving the other live JS identical. No release files are written. `compare.py` rejects mismatched inputs, contact streams, cameras’ alpha masks, work counts or asset hashes. If other shader work lands between captures, take a fresh pair.
- `render.mjs` reads the camera, Three’s actual packed shadow target and an independently rendered PCF receiver. It tests all 20 curtains at both tiers, a witnessed Ghost split across both thresholds, and a full Keelwing under the production High and Cinema sun. The white receiver is a diagnostic, not additional gameplay geometry.
- `lifetime.test.mjs` is a no-image CPU ownership test with real staged GLBs and original Shipyard material hooks. It exercises the active Eclipse + Earthshine chain, warm-up failure and retry, paint failure, bad mounts, rebind, per-bank pooling, material disposal and split expiry.
