# Native lifetime probe — offline, not a Unity player

## Current production sources

From `D:/space pirates` with the installed .NET SDK / .NET 8 runtime and cached Unity + HDRP managed references in `Tests/Wreckage/bin/Release/net8.0`:

```sh
python -B Tests/NativeLifetime/production.py
# Or a shorter targeted run:
python -B Tests/NativeLifetime/production.py malformed owners uploads stale dispose rootFirst reset stations manometer lamps gallery
```

The default writes `Evidence/NativeLifetime/production/full/` and a subset or nondefault `--cycles N` writes `production/spot/`. Use only the ledgers listed by that run's `verification.json`; check `inputChangesDuringRun` against `inputs.json` after concurrent edits. The production script compiles a snapshot of all runtime sources against the real managed API with C# 9 and warnings as errors. It never applies the candidate or modifies the frozen recorder. No restore, editor, network, install or user save.

The production `cost` probe uses five fresh processes with tiered compilation off for the allocation window only. All five must agree byte-for-byte. Compare cold results only to a run under the same JIT policy: the legacy default can promote during the first load. These bytes include the recorder, not Unity device memory.

The .NET 8 probe adapts private **test** copies: it excludes `Placards` with the headless HUD, keeps production `Stations` and `Manometer`, and checks one static tear per wreck until expiry with no live animated copies. It reuses `Tests/LifeFix/Owners.cs` for four-hull parser faults, isolated ownership and five fresh allocation samples. `production/*.cs` adds setup and upload failures, non-first stale cache slots, failed reload + retry, deferred/double disposal, and reversed registration order. Stale tests explicitly expire generated handles only, leaving managed wrappers alive. `reset` runs after all users exit; the final `good retry` is separate from the empty-cache checkpoints. See [production results](../../Evidence/NativeLifetime/production/report.md).

`gallery` uses three real deck entries per hull, a same-design bystander, and a cabin round-trip to verify the opened stern, full restoration and teardown. `lamps` checks the four cabin lamps and all ten rail lamps on the actual stage. Both use managed recording doubles; neither substitutes for a Unity player capture.

## Historical experiment only

`run.py`, `candidate.py` and the original top-level C# recorder are authenticated inputs for the earlier comparison. **Do not run the old writer on current sources**: its patch describes a pre-integration tree and its outputs are the original audit. The historical options and measurement boundaries follow.

- Default: run unmodified then candidate in separate processes per scenario. `--cycles N` changes ordinary voyage count (default 48). `--case yard|normal|marathon|raid|fleet|far|png|crest|stage|wake|berth|finish|livery|lode|swap|rootFirst|reset` selects one. `--original` runs the original gate only and intentionally returns nonzero if it finds ownership failures. Rerun the full command after spot checks to refresh the complete evidence set.
- `run.py` snapshots runtime scripts once, then compiles **each version** with local Roslyn, C# 9, warnings as errors, Unity defines and real Unity/HDRP references. The separate .NET 8 executable runs the actual `Flight`, `OrbitalStage`, art loaders, effects, simulation and local session with Unity CoreModule value types and same-namespace boundary replacements. `candidate.py` checks unique source anchors and writes only in the private snapshot. `candidate.diff` is the exact review diff; it is not applied to the project.
- `yard` checks both tiers of all designs, twin ownership, warm identity and the Shipyard catalog. `normal` and `marathon` deliberately control snapshots, hit locations, repair completion, LOD distance, culling, boarding, skinned movement, split expiry and re-entry. `raid` issues local focus and lance orders and runs real `Flight.Update` / `GameSession.Tick` with no world edits. Healthy paths must match by activity, cache size, GC witnesses and producer counts/peaks across both versions.
- `Assets.cs` reads shipped SCF2/HBR1/HCR1 data, copies real mesh arrays and records uploads, map bindings and HDRP validation calls. PNG checks are header-only. Imported templates use names from `RenderAssets.cs`; shaders, textures and built-ins are borrowed. `Boundary.cs` substitutes transform math, clocks, input, preferences, slot, lighting setup beyond `Finish.Preload`, HUD and sound. Actual save, online and voice operations are forbidden. No GPU, shader execution, native allocator, automatic engine unload, rendering quality or memory in bytes is measured.
- `Scene.cs` holds modeled Unity objects until a deferred `Destroy` flush. Scene teardown cascades through children and components, **not** referenced assets. Checks reject stale bindings, borrowed destruction and repeated asset releases. Only modeled resources/components are counted, not engine internals. `Contract.cs` subtracts boot objects and the exact objects reachable through seven cache owners, never an allocation-site whitelist. It checks released stages and property-block stand-ins using weak references after GC; the separate native ledger is intentionally not cleared by GC.
- Faults are memory-only, one scenario per process. Bad tails, failed PNG decode, missing files and material validation exceptions are injected, not faults found in the shipped assets. `swap` forces the same ID to acquire a different design; `rootFirst` destroys the stage hierarchy before the host; `reset` calls resource owners’ registration hooks with no automatic engine unload, never during live play. `failures` records expected exceptions as well as any secondary teardown fault. `stagedDebris` counts failed craft groups still under a live stage, separately from post-exit orphans.

See `Evidence/NativeLifetime/report.md`, `verification.json`, `inputs.json` (SHA-256), `candidate.diff` and `{original,candidate}-*.json` for scope, per-site totals/peaks, checkpoints and failure traces.
