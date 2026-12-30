# Footing · offline case 74

Run from `D:/space pirates` in Git Bash (installed Python 3.10+, .NET SDK 8, Git). No network, game build, Editor, transport or save needed. This is an executable replay of real simulation commands, not an interactive renderer. [Results and tradeoffs](../../Evidence/Footing/report.md) · [private diff](candidate.patch).

```sh
python -B Tests/Footing/run.py baseline    # expected 1: overlap reproduced
python -B Tests/Footing/run.py candidate   # expected 0: regular clearance and gameplay
python -B Tests/Footing/run.py both Simulation Reach BoardBalance Trials StationRace
python -B Tests/Footing/verify.py          # recount logged measurements; recheck patch, meshes and suite parity
```

`run.py` executes Footing twice per side and compares stdout and exit status, using the same private DLL in a fresh process. `both` returns nonzero if either side fails. The Footing executable distinguishes failed rules (2) from failed separation (1). The intentional 24-on-one-hatch overload has its own measurement and relaxed 0.50 m floor; its E prompt, stability and defender position checks are mandatory. The verifier requires all five companion suites to pass and match across variants, ignoring only soak wall time.

`Evidence/Footing/baseline` and `candidate` are private copies, not project source links. Manifest hashes pin the rules and the unmodified external scenarios in `harness`. Source drift is printed but never folded into a replay. If snapshots are absent, the runner copies the local Simulation/Session subset (no `Direct`, `SoloSlot`, `VoyageFile`) and applies the patch with `git apply --no-index -p4` **only** to the private candidate. It never patches the game. The CLI, temporary data, NuGet state, and each `dotnet run --artifacts-path` are isolated under `Evidence/Footing/.work`. Restore sources are empty. Reach reads shipped ship meshes via its original `CallerFilePath` root; `measure.py` reads actor meshes and joint groups. StationRace temporarily pins only this runner and its child to one logical CPU as required on Windows.

## Play sequence

- `Boarding.cs` reproduces the two Insurrection fights, then runs each of 02, 05, 10 and 24 with 12 humans, three E round trips, keel access and a whole-watch suit loss and recovery. The captain returns to the helm, the other 11 below.
- `Case.Disable()` launches Keelwing vs Shearwater with normal launch spacing. Intact boarding is rejected. Use the captain's storm lance on Drive; wait 15 ticks. Move all defenders topside. Board with 2 through 12 rivals, switch decks, try illegal bulkhead fire, return, reboard in reverse order and strike. A second run posts a guard at the landing; another walks both watches to a single E pad and then sends everyone below.
- `Routes.cs` covers port with both crews, all three vendors, releasing on top of a bystander in either roster order, uninterrupted diagonal movement and rail clamps, bow convergence, all 12 mounted stations and occupied repair claims. The last check sends the deck command through 12 in-memory `GameSession` replicas and compares decoded positions to the host. No direct HP, wound, loadout, teleport or combat-timer edits in Footing.
- `TRACE` rows encode `id:rank:aboard:x,z` at full round-trip precision. `contact.py` uses only those on a common floor, comparing both local X conventions with the same rig geometry. The CSV-like numeric fields in `summary.json` have explicit legends. The ordinary replay uses 30 simulation steps per second, not wall time.
