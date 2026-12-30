# WatchFix — crew relief and fleet fire orders

**Reproduced 172 failures, corrected all 172.** The pre-edit run (`before/`) had 516 passes and 172 failures in 688 cases. Its JSONL matches the historical WatchAudit baseline byte-for-byte. The current-rule run (`after/`) passed 720/720, including all 476 comparable earlier passes with unchanged traces. All 12 adjacent guard suites returned zero.

| Scenario | Before → after on real orders |
| --- | --- |
| 8 short-crew pressure emergencies | Dispatch in 126 ticks while walking or 78 while placing → 6 either way. All eight suffocated → all eight survived, sealed and fully replated. |
| 4 short-crew drive failures | Dispatch in 70–71 ticks → 4–5. Only one optional plater diverted. |
| 80 Standby requests while approaching or 89 ticks into deployment | 0 → 80 jobs immediately available for a captain to take over. Human work and launched robots keep their deadlines. |
| 80 AI-led escort volleys | Real bolt aimed at Hull → ordered ForeSail on the selected vessel. The 40 disabled escorts each fired one extra round after hold → none. All 40 human controls retained Drive. |

**Boundaries.** Free hands still go first. In combat at 20+ hull only unlaunched, sealed skin work can be interrupted, first for open breaches and then for at least 38 uncovered drive loss. Existing routes, placements and autonomous repairs count as covered. A 17-point strike followed by a 42-point lance showed why the largest uncovered drive hit goes first on diversion: fixing the smaller one still leaves the ship disabled and costs a second plater. The ordinary queue is unchanged. In the audit's four 41-point stalls the restart frame matched the proposal, with 17 rather than 24 remaining drive loss.

At frame 5688 in `pressure-walk` 02/3, both runs had 16.58771 reserve and a loss forecast of frame 6288. The old seal was due at 6367; the new one completed at 6247. Reserve stayed at 1.1219659 through full structural recovery. No air, hull, speed, reload or repair clock was granted. Standby cancels unfinished AI placement, so even tick 89 progress is lost. After the 90-tick handoff the autonomous 450-tick tool continues. Fleet orders are read before the drift branch on each six-tick watch; sight, hostility, arcs and reloads still gate shots. Hold does not delete rounds already in flight.

**Test compatibility.** The exact old audit on the current sources (`legacy/`) reports 448 passes and 240 setup errors: 200 look for bare `appoint` instead of the visible hand-and-prize-bound row; 40 expect immediate fire by a replacement gunner on a hot post. These are recorded, not counted as passes. The current suite uses the exact visible appointment key, preserves the 648 non-battery cases, tests takeover through the true reload deadline in 40 cases, and adds 32 edge cases. Changes in Session and battery code were separate from these watch edits. Both current and legacy builds used the same game hashes. Each watch trace replayed byte-identically in a second process under SDK 8.0.408.

**Guards:** 15 HandoverFix checks, FrameTime.Life, Reach (including suit, reserve, repair and disconnect boundaries), Trials (108,000-tick soak), Triage, Simulation, Session, ArcSafety, AllegianceFix, PrizeFix, FirstWatch and ShipLog. `after/results.json` contains logs and input hashes. These are shared-rule and presenter tests plus local handover loopback, not Unity or native input/rendering checks. Replay: `Tests/WatchFix/README.md`.
