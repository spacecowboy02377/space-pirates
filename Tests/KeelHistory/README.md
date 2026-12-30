# KeelHistory — offline Flight 04.4 rendering checks

This is a private candidate, **not** a game checkout or a deployment. Start at `../../Evidence/KeelHistory/report.md`. The two changes are independent; `both.diff` is exactly `pose.diff` followed by `shutter.diff`. Do **not** apply all three. The only game targets are `Playtest/src/motion.js` and `Playtest/src/optics.js`. The diagnostic harness and captures are not part of the patch. The earlier edge-case reproduction in `before-tie/` is **not** the candidate.

## Replay on this Windows host

Use Git Bash from `D:/space pirates`. The frozen sources, local staged resources, and deterministic `Evidence/KeelHistory/tape.jsonl.gz` already exist. Requires the existing `Playtest/node_modules`, Git, Node and GPU Chrome installation. All game and browser jobs run offline; no endpoint or transport, Unity, microphone, saves, or interactive profile. Run **one at a time**; use a fresh name for each output directory. No command below applies a patch to shared source.

```bash
K=Tests/KeelHistory
git apply --no-index --check "$K/both.diff"
node "$K/lab.mjs"                     # hashes + byte-exact stock release rebuild
node "$K/pack.mjs"                    # privately apply and compile the full candidate
node "$K/run.mjs" quick-check both probe
node "$K/run.mjs" new-fleet both full  # 4 hulls x all settings, independent histories
node "$K/crew.mjs" new-walk both       # captain reference, CPU triangles
node "$K/trail.mjs" new-pulse          # single-frame contribution carried forward
node "$K/composite.mjs" new-hud        # compare browsers with stock vs patched Ocean.post
node "$K/caps.mjs" new-caps            # 1080p High + 1440p Cinema
node "$K/stability.mjs" new-hold      # jitter, 120 ms stall, matched resolve timer
node "$K/cost.mjs" new-time           # GPU timers: A/A then alternating A/B and B/A
node "$K/edge.mjs" both               # same-plane detail still blurs, remote wall excluded
```

Optional negative tests: `node "$K/edge.mjs"`, `node "$K/run.mjs" new-red stock probe`, and `node "$K/crew.mjs" walk-red stock` **should fail** on 04.4. `edge.mjs` and `pack.mjs` regenerate their specific JSON. `bash "$K/bake.sh"` can regenerate the packet tape with the installed .NET 8 SDK in a private build directory (local restore sources only); the captured data need no restore/rebuild. `python -B "$K/witness.py"` regenerates the contact sheet from the canonical saved arms, not from new labels; requires the installed Pillow and Windows Segoe fonts.

## Where the evidence comes from

* `frozen/` is a SHA-indexed snapshot, not current live art. `lab.mjs` checks every frozen file against `Evidence/KeelHistory/inputs.json`, rebuilds `flight.js` and `pcm.js` and requires the original staged hashes. `pack.mjs` applies the candidate to a throwaway private copy and compiles both full entry points in memory. The two pre-existing replay archives listed in the input index were never used as a simulation source.
* `Tape/Program.cs`: real single-player `GameSession` and `Instruments`; `World.Act` for controls; explicit `World.Hit` to cut a curtain then split the hull on cue. No live host. `start.mjs` replays 30 Hz authority at 60 Hz render intervals, controls the clock and seeds randomness during advances. A complete sequence is advanced before each measurement, not reconstructed from isolated stills.
* `shot.mjs`: A/A before attribution, paired independent histories, object-omission depth masks, distant-colour, no-shutter, no-history, same-history and HUD controls. `crew.mjs` computes a separate reference from actual posed vertices. `trail.mjs` branches the history at a single frame; only the shutter response on visible ship samples changes. `composite.mjs` additionally lets the original camera own all cuts without manual synchronization. The compositor uses the real HUD, scope, radar and rescue card, not the interactive entry bridge.
* `*.diff` are relative to the game root. For integration elsewhere use **one** of `git apply --check --no-index <absolute-path-to-both.diff>` or the equivalent command for an individual hunk file from that copy's root. Apply there only with permission, then rebuild Flight normally. Re-run with fresh frozen inputs before combining with other workers' art or depth changes.
