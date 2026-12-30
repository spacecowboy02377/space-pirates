# 66 · Unity resource rollback and ownership

**Nine production resource scripts changed.** [Review diff](owned/delta.diff) · [Reproduction](../../Tests/LifeFix/README.md) · [Hashes and comparison results](verification.json) · **[Stage + combat handoff only](integration.diff)**. The two shared production files were not edited. Builds and probes ran outside Unity using private copies; all 161 NativeLifetime input hashes were checked using the original 61 scripts in `before.zip` and the remaining recorded inputs. The original candidate and manifest matched their recorded SHA-256 digests.

## Rollback

| Isolated check | Original | Fixed resources only |
|---|---:|---:|
| [34 malformed/rejected fixtures](owned/malformed.json): near and far SCF2 for all designs, rejected PNG, HBR1 and HCR1 tails | [844 unowned handles](before/malformed.json) | **0** |
| [Six validation exceptions](owned/owners.json), successful retry, already-destroyed sail filter and repeat tear disposal | [22 unowned at exit plus stale access](before/owners.json) | **0**, no stale access |
| [Registration reset after all users have exited](owned/reset.json), three rounds without implicit engine unload | [105, 205, 305 unowned](before/reset.json) | **0, 0, 0**, empty caches at each reset |

Faults were injected in memory. Earlier handles survived rejected loads; the correct original exception reached each caller, valid assets reloaded, twins reused the successful cache and duplicate asset releases remained zero. These are not malformed shipped files.

- `FleetMesh` publishes only a complete tier. A fixed array records just its meshes and private paint/map pairs before risky decode/upload. Batches are values, not per-batch heap objects. Shared Finish materials stay borrowed. Registration releases each generated cache through its own owner: FleetMesh, Harbor, StallSigns or Finish, never imported maps, templates or shaders.
- Failed Finish validation, Livery palette creation, Lodes validation and IonWake/Berth construction now release their own partial allocations. Lodes delays creating the scene root until materials succeed. The [original candidate](experiment.json) still lost **one Berth mesh** if the enamel Finish threw between `Bake` and `Part`; the fix registers each mesh inside `Bake`, including both channels. `SailDamage.Clear` skips a dead filter but still retires its torn copy. No changes to tear selection or LOD thresholds.

## Healthy paths

[Original](before/verification.json), [resources only](owned/spot.json) and [private original-stage integration](paired/verification.json) matched all four healthy cases (`yard`, `normal`, `marathon`, `raid`): producer counts and peaks, direct/cascaded retirement, cache size, activity, validation count and GC witnesses. In **48 voyages / 144 fights / 12 same-frame restarts**, each recorded 852,547 creations, 852,103 retirements, 3,657 peak including borrowed, 444 identical owned cache handles across exits and zero unowned. GC retained none of 60 stage or 1,356 property-block weak references.

| Managed bytes including recorder | [Before](before/cost.json) | [Old private candidate](experiment.json) | [Fixed](owned/cost.json) | Fixed − before |
|---|---:|---:|---:|---:|
| Load all eight cold tiers | 145,602,392 | 145,609,656 | 145,600,136 | −2,256 |
| Eight passes over warm tiers | 5,648,784 | 5,648,784 | 5,648,784 | 0 |
| Sixteen warm fixture assemblies | 25,607,048 | 25,610,120 | 25,604,488 | −2,560 |

[Initial ordinary-GC observations](allocation-diagnostic.json) varied between processes. The final microbenchmark requires identical measurements in five fresh processes per variant, reserving a no-GC window only for this comparison. The lifetime cases run with normal GC. These are .NET thread allocations and modeled native calls, **not** frame time, GPU/Unity allocator bytes, actual PNG decoding or proof of engine unload order.

## Integration boundary

A separate [63-script working-tree snapshot](current/inputs.json) passed all [ten isolated checks](current/spot.json) and reproduced the [ten integration failures](current/verification.json). Its [private handoff build](handoff/verification.json) differed in **only `OrbitalStage.cs` and `CombatArt.cs`** and passed all 20 cases, with all four healthy paths matched against that same snapshot. The two shared files still need integration by their owners. After integration rerun `python -B Tests/LifeFix/check.py current`.

The [unwired control](unwired/verification.json) keeps the newer Stations stage and combat changes. Ten integration cases remain red without their owners: `fleet`, `png`, `crest`, `stage`, `wake`, `berth`, `finish`, `livery`, `swap`, `rootFirst`. Failed groups still attached to a live stage count as debris even if later stage exit would remove them. [Applying only the two-file handoff privately](bridge/verification.json) passes **20/20**, including all four exact healthy comparisons with that control (normal: 853,267 created, 852,823 retired, 3,669 peak, 444 cached). The newer stage has its own scene load; compare within each pair, not across snapshots.

- `OrbitalStage.cs`: release partial berth and kit on constructor failure, build a replacement before retiring a valid craft, parent actors before fitting, and gate scene-only resets on the live root. **`Stations.Dispose()` reads a renderer**, as shown in [the teardown trace](unwired/rootFirst.json). Keep private asset cleanup outside that guard.
- `CombatArt.cs`: destroy the failed craft root and unattached crest vessel, and guard only the root access in `Craft.Dispose` after releasing wake, wind and torn assets. No FX timing changes.
- [Legacy replays](legacy.json): Shipyard, LOD, Harbor, StallSigns, Livery (3,000 refits), Berth (40 signals) and FarTears (2,978 hits, 8,748 triggers). The hit tape, eight cut streams and handoff were byte-identical to the frozen FarTearsFinal run. Four geometry-only test doubles lack registration or Destroy declarations; [test-boundaries.diff](test-boundaries.diff) is separate, used privately, not applied to shared tests.
