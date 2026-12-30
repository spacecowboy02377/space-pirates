# Repel — private boarding replay

From `D:/space pirates`, with the installed .NET 8 SDK, Python and Git:

```sh
python -B Tests/Repel/run.py hand
python -B Tests/Repel/run.py --proposal hand
python -B Tests/Repel/run.py --proposal chase decoy empty active-officer active-pair
python -B Tests/Repel/run.py --proposal solo65 solo-raid tempo
python -B Tests/Repel/run.py --joint --proposal
python -B Tests/Repel/verify.py
```

`run.py` compiles *only local copies*. `obj/frozen` is the initial capture of shared rules, shared Session except Direct, and adjacent tests. `--joint` uses a second independent capture, `obj/joint`, taken after emergency-watch and other concurrent edits. Missing snapshots are created on first run. `--refresh` deliberately replaces the selected private snapshot from the current tree: don't use it between comparisons. For a fresh production check after integration use `--joint --refresh` **without** `--proposal`. Leave off `--record` to preserve these historical comparisons. `--proposal` applies `repel.patch` with Git inside the corresponding private `obj/proposal` or `obj/combined`, not the working project. The single hunk is for the parent to review, not an installation step. The SDK home, restore source, caches, temp, bin and obj are scoped here. No host, socket, save, renderer or Unity run.

For full evidence, run with `--record` and no case filters. Repeat for `--suite BoardBalance`, `--suite FirstWatch`, `--suite Trials`, `--suite SimulationTests` and `--suite SessionTests`, in each of the four flag combinations above (no flags, `--proposal`, `--joint`, `--joint --proposal`). Build one suite at a time within each lane. The runner compares fresh processes before saving traces, except the timed Trials soak. `ConsoleOutput.cs` sets UTF-8 in the private process, including when hosting the otherwise unchanged original suites. `verify.py` compares these **historical** red/green results, source and patch fingerprints, scenario keys, stationary timing grid and control reports. It ignores only wall time within each soak pair.

- Exit 1 from the unpatched Repel audit is intentional: the same policy requirements apply to both versions. Exit 2 denotes setup, invariant or empty-selection errors. Exit 1 from patched BoardBalance is also expected: `watch-yield` and `watch-hand` explicitly demand the former automatic capitulation or the surviving passive boarder. No existing test was weakened or edited. All other suite exits should be zero.
- Each output row is keyed by **defending** design, except `solo65`, `solo-raid` and `tempo`, where it is the **player** design and `02->05` names attacker and defender. `A` and `D` mean attacker and defender. Slot 0 is the captain, 1/2 officers, 3+ deckhands. `party` lists the four home HP values by slot, including hands who stayed home. `+45:D0>3 cutlass@3.07` is a captain hitting attacker slot 3 at 3.07 m, 45 ticks after boarding. Ranges are measured from both actors just before the watch runs, not from their post-movement or respawn positions. `P/R` in the timing grid records prizes/repulses, not pass/fail.
- `Program.cs` checks launch and landing, ranks, damage and impact signals. `Tactics.cs` covers the manually walked positive control, repairs during pursuit, split layers, withdrawal/re-entry, and active attacks. `Supply.cs` spends real rounds, tests caretaker takeover, depleted reserve and docking. `Solo.cs` uses real Raid encounters and shared controls. None of the new battles write positions, inventory, wounds, clocks, HP or agent choices. All new damage comes from real commands or the watch. Stock sibling suites retain their own fixtures.

See [findings](../../Evidence/Repel/Notes.md) for the policy, timing trade-offs and comparison logs.
