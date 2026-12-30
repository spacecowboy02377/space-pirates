# Task 66 · Private ownership regression tests

From `D:/space pirates`, use the installed .NET SDK and .NET 8 runtime, cached Unity/HDRP references and `python -B`. No editor, player, restore, network, installation or user data. Builds use fresh temporary directories in `Evidence/LifeFix`, removed on exit. Keep `before.zip`, `pre-wiring.zip` and `integration.diff` there. The original [NativeLifetime](../NativeLifetime/README.md) inputs and ledgers are read-only; **do not rerun its writer** to test these edits.

## Run the relevant check

```sh
# No stage or combat wiring required. Uses stored before/cost.json for comparison.
python -B Tests/LifeFix/check.py owned malformed owners cost yard normal marathon raid far lode reset
# After integrating the two shared files, run on all current project sources:
python -B Tests/LifeFix/check.py current
```

A subset writes `spot.json` plus the named case ledgers, `inputs.json` and `delta.diff`. A whole run writes `verification.json` instead of `spot.json`. Always compare the input hashes before associating a spot check with an earlier full run. If rebuilding all evidence, run these commands in order, including the **expected negative controls**; `compare.py` checks the precise failure sets, not merely an exit code.

```sh
python -B Tests/LifeFix/check.py before    # negative: original 61 scripts, 15 failed cases
python -B Tests/LifeFix/check.py owned     # negative: only the nine replacements, ten wiring cases remain
python -B Tests/LifeFix/check.py paired    # original two wiring hunks on private copies, all green
python -B Tests/LifeFix/check.py unwired   # negative: newer stage/CombatArt, still ten wiring cases
python -B Tests/LifeFix/check.py bridge    # same newer pair plus integration.diff, all green
python -B Tests/LifeFix/legacy.py          # older geometry doubles, private copies only
python -B Tests/LifeFix/compare.py         # verify the above controls, scopes, hashes and original candidate
```

`before` checks all source bytes in `before.zip` against the NativeLifetime SHA-256 manifest, and all remaining listed inputs against the project. Each mode checks this manifest and its recorded digest plus the original candidate digest. `owned` replaces only the nine named resource sources. `paired` uses only the stage and Craft portions of the original candidate, without replacing recent resource work. `unwired`/`bridge` start from `owned` with the stage and combat versions in `pre-wiring.zip`; `bridge` applies only `integration.diff` to those private copies. The controlled snapshots avoid attributing parallel game changes to these fixes.

Before integration, `python -B Tests/LifeFix/check.py current` followed by `python -B Tests/LifeFix/check.py handoff` compares the entire working tree against a private copy with only `integration.diff`. The second command requires both patch sections to apply and all other current script hashes to match. After handoff use **only `current`** on the live project; the patch is not intended to apply twice. Neither mode compares unrelated project changes against historical scene totals.

## What the checks mean

- Every variant compiles the actual script snapshot against cached Unity/HDRP managed references with C# 9 and warnings as errors. A separate .NET 8 probe uses NativeLifetime's deferred-destruction ledger, Unity math, real fixtures and existing managed boundaries. Only a private copy of the entry point is made partial for `Owners.cs`. Like the excluded CanvasHud, the new HUD helper `Placards.cs` is unnecessary in the probe; both are included in the API compile.
- `malformed` checks all four hull designs at both tiers with a tail byte, truncated final index, invalid final index and forced PNG rejection, plus HBR1/HCR1 tails. It checks original exceptions, live prior handles, rollback after a destruction flush, valid retries and warm cache identity. `owners` directly rejects Finish, IonWake, both Berth validation sites, Livery and Lodes without stage noise. It also disposes a torn sail twice after its filter has died.
- `cost` compares `GC.GetAllocatedBytesForCurrentThread()` in **five identical fresh processes** per snapshot. Only this microbenchmark reserves a bounded 256 MiB no-GC interval; startup and collection can otherwise move CLR cache allocations between samples. It fails on variation, a positive delta or a producer count/peak change. All lifetime, GC witness and gameplay scenarios use normal collection. These are managed bytes including the recorder, not native memory, frame time or GPU measurements.
- `legacy.py` supplies missing cleanup declarations to four geometry-only test doubles **in the private build**, emitting `test-boundaries.diff` for review. Unexpected template release throws. It runs Shipyard, LodLoad, Harbor, StallSigns, Livery, Berth and the frozen FarTears replay. Frozen simulation inputs keep unrelated gameplay changes out of the byte comparison. It does not modify shared tests.
- `compare.py` also compiles the original experiment privately and checks its owner-fault and allocation behavior separately from the final implementation. See [results](../../Evidence/LifeFix/report.md). Registration resets are tested only **after users exit**, never as a live-play cleanup routine. PNG failure and validation exceptions are injected; this is not evidence of corrupt shipping data or engine unload order.
