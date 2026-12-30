# 125 · Integrated KeyParity

| Replay | Cases | Turns | Checks passed | Divergent worlds |
|---|---:|---:|---:|---|
| [Integrated](results.json) · [cases](cases.tsv) · [repeat](repeat.json) | 146 | 1,992 | 635/636 | `stations.cycle`, turn 43 only |
| [Private change](candidate/results.json) · [cases](candidate/cases.tsv) · [repeat](candidate/repeat.json) | 146 | 1,992 | 636/636 | None |

Both sides reproduced byte-for-byte in two fresh processes each. The only changed event was turn 43. The only game source changed **in the disposable copy** was `Simulation/Navigation.cs`; the staged `web.mjs` imports point to the existing Playtest renderer. [Input and patch hashes](candidate/navigation.json) · [proposed one-line diff](../../Tests/KeyParity/neutral-release.patch).

## E release is not a walk

With the normal six-hand watch, select **I → Starboard 2** (`gun:3`) then press and release **E** without a tick. At the dismount both captains stand at `(2.55, 4)` beside a cabin hand. WebGL sends `move(0,0,0)` on release (`flight.js`, `publishMove`); native Flight never armed lift and sends no movement. `World.Act` calls `StandClear` on the neutral packet and relocates only WebGL to `(1.17, 3.2)` on frame 4, a 1.595 m difference. At the next sampled turn (frame 6), both stand clear and both can remount the same gun. The divergence is real but transient; no failed remount was observed.

Limit pre-tick placement to `o.x!=0 || o.z!=0`. Keep neutral packets, lease clearing, post checks and tick-based separation. `stations.walk-off` also requires actual sideways steering before the first tick to reserve a clear spot immediately, retain the prompt and advance from that spot. A separate private Roslyn run of the unchanged Footing checks returned [identical output](footing.log) before/after: 136 stationary checkpoints, zero crowded, minimum 0.9044 m. Moving crossings are intentionally permeable.

## Coverage and limits

- All 45 controls outside Options, all four hulls, Free sail and Raid, solo/host/guest contacts, 150 Options checks, nine fresh and nine delayed input pairs, 13 guest cases. Real launch handlers now select the matching mode, crew, berth and design; initial neutral and recovery packets are checked. Game startup and persistent storage remain outside the in-memory replay.
- The actual native button highlight and web class, F command, Gunnery row and strip click are checked against target-bound Hold and Switch behavior. Guest walking is measured from the assigned berth, not from zero. Signed keel axes, neutral release and the specific purchases and price changes are checked on both clients. No claim of ledger durability, OS input, rendering, socket transport or live audio. No game services, Unity, real saves or shared builds.
- KeelMove’s isolated camera replay also ran with these hooks: 34 cases, 355 checks passed. Its own runner and evidence were not edited.

From the game root, run `node Tests/KeyParity/repeat.mjs` (exit 1 while the regression is present), `node Tests/KeyParity/inspect.mjs --first --failures` and, before integration only, `python -B Tests/KeyParity/candidate.py` (exit 0). The candidate uses KeelMove’s read-only staging helper but never runs its entry point. After the fix lands run the normal replay without the patch. [Historical report](report-27.md).
