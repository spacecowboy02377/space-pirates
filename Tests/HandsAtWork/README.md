# Hands at Work — online officer replay

Run from `D:/space pirates` with the installed .NET 8 SDK, Python 3.10+ and Git. No server, editor, mic, package downloads or save files are needed.

```text
python -B Tests/HandsAtWork/run.py --paired quiet defence fleet escort
python -B Tests/HandsAtWork/run.py --paired --neighbors --proof crew-02
```

Use a **new** proof name each time. With no names after the options the runner executes every replay. `--paired` compares the same frozen source before and after `crew.patch`, in two disposable builds under `Evidence/HandsAtWork/`. No patch is applied to the live game. `--neighbors` adds private copies of ClaimRace, BridgeDeck, RoutePlan and Convoy. With `--proof`, full transcripts, a copy of the proposed diff and SHA-256 input/trace metadata stay in the named evidence directory. Otherwise the transcripts print to the console only.

- No mode flag: real current game, no patch. Exit **3** means all gameplay checks passed but the requested officer cues are missing (see `GAP`). Exit **0** means all cues and gameplay checks passed. Use this mode after integration, not `--paired`.
- `--candidate`: test just the temporary patched source, expecting 0. `--paired`: require a red HUD baseline, a green candidate, complete identical gameplay traces, unchanged input files, and green requested neighbor suites. Gameplay, missing replay and build failures are not accepted as baseline HUD gaps.
- The diff is restricted to the shared presenters `Session/Telemetry.cs` and `Session/Panels.cs`. Keep it private until reviewed. No new role, button, rule, network field, economic event or clock. For review, inspect `crew.patch` with the test transcripts; do not apply it to an already-integrated tree.

## What the tests do

`Session.cs` creates a playing host plus two guests or an uncrewed harbour with three guests. Every guest has its own `GameSession` and `Instruments`, ordinary hello/accept, `Send`/`Receive` and 10 Hz decoded snapshots. Both officers use the same callsign on purpose. The launching captain picks the design and a three-berth crew; the guests join that vessel (#1 here), including the host-ship shortcut on a playing host. Different design preferences on the join packets must not change the ship. No direct calls to `World.Act`, position edits, seeded balances, fabricated shots, scripted damage or skipped world ticks.

UI verbs go through `Instruments.Press`, including actual keys on clicked rows, selections and local panel toggles. Walking uses the clients' `GameSession.Input(move)` path. Assertions distinguish local refusal, authoritative denial, unconfirmed input and accepted snapshot. Each trace hashes timed actions, local selections, actual inbound packets and outgoing frames/refusals. Random welcome tickets are omitted; each trace includes ending wallets, tick, received frames, remote orders and refusals. These are in-memory logic and HUD readout tests, not a person study, socket latency test, browser rendering test or native Unity build. Neighbor suites are separate regressions and may use their own constructed fixtures.

| Selection | Coverage |
| --- | --- |
| `quiet` | Clean first trip: gun and watch selected before sailing. No contract or previous docking. All three operate the same cutter, both officers return to watch without leaving their posts, captain sells. |
| `iron gold ram ghost long-gold long-iron` | All four hulls, every 10–60 second duration. One officer walks to the factor. Try stale post selection, denied helm/course/home/dock, overlap and handoff, exact last unpaid tick, personal contract, remainder, Voyage log, empty redock. |
| `reset` | Unrelated lock, covered and uncovered cancellation, movement, pending post, last hand leaving, personal retarget, EVA priority. |
| `defence` | Two matching live raids. A gunner backs up the cutter, reacquires the enemy, matches the captain and lands a shot. A lookout marks; compare the exact incoming bolt with and without interception. Check repair priority during extraction. |
| `fleet` | Both officers board, captain accepts. Appoint the defeated AI captain to its captured ship. Verify ore order, recall, both officers still working the miner, port return, clearance and three-way settlement. |
| `escort` | Same boarding, but promote a human by ID. Verify order refusal/release/recall, valid friendly lock, no friendly damage, empty escort service and two-way miner settlement. |

See `Evidence/HandsAtWork/RESULTS.md` for interpretation, controls and limitations.
