# KeelMove · integrated Footing replay

[Reproduce](../../../Tests/KeelMove/README.md) · [Original failures](repro.json) · [Instrumented failures](before.json) · [Current](current.json) · [Boundary](boundary.json)

**All 32 original cases retained; two H-panel click cases added.** Current replay: 34 cases, 634 steps, 355 checks, no failures, no differing steps or divergent worlds. This is an offline controller and camera projection test, not native rendering. The original paired screenshots and traces one directory up were not regenerated.

The two cabin release failures and one deckhand failure were invalid position assumptions, not reversed input:

- Cabin A and W each stopped 0.8 m from another hand. Release cleared the axes instantly without moving the hand. At frames 7 and 25, `StandClear` moved the idle hand to an open pad with 2 m clearance and the same Up prompt. Free stops stayed put. The test now separates release, placement and subsequent idle ticks.
- The deckhand re-entered the cabin at (−0.41, 0.82). D moved X to −0.21 on the first tick, while both guests still saw the keel. After acknowledgement X went from 0.19 to 0.79, screen X from 12.58 to 52.29 px in the managed Unity projection and 12.88 to 53.55 px in Flight. The regression checks the accepted order and signed motion from the real landing, then compares two displayed frames in the same room.

| Session behavior | Failed checks | Discriminating result |
|---|---:|---|
| [Integrated](current.json) | 0 | Under the keel A/D moved left/right on both cameras; E claimed both leak fixtures. |
| [Remove keel conversion](reverse-keel.json) | 68 | A/D failed across all four designs. W/S remained correct. Both E attempts left the wound unclaimed. |
| [Also reflect cabin X](reverse-cabin.json) | 27 | Cabin, held transitions, boarding cabin and both returning guests failed; keel checks stayed green. |
| [Bypass guest conversion](reverse-guest.json) | 12 | Only officer and deckhand cases failed, before and after acknowledgement. |

All four runs used the same controls and source hashes apart from the intentional private `GameSession.cs` change. Both H-panel click routes claimed the selected wound at frame 11, transferred to the robot at 101 and restored 90 → 100 hull at 551. The boundary comparison passed 12 checks per convention including the original AuthorityShift cases; both watch repairs claimed at 16 and installed at 106 under either sign. `verify.py` checks the expected failures, IDs, inputs, worker outcomes and matching source pairs rather than treating a failed launch as a successful negative control.
