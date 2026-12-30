# Two superseded default watch expectations

Captured with the unmodified `Tests/BoardBalance` on this task's current sources (not the earlier Repel freeze). Input hashes, all 31 actual results and the exact two failures under the isolated proposal are in [original](historical/original/BoardBalance.txt) and [proposal](historical/proposal/BoardBalance.txt). Both use `--strict`. The unaffected `watch-hold` expectation still passed; all 28 non-watch rows were identical.

Original output, verbatim:

```text
PASS watch-yield: Silk Knife Surrendered 87t after boarding, 240 HP, full hull/air; 3.07m, skipper hits=0, watch hits=2, passive Captain HP=165.00
PASS watch-hand: Silk Knife Surrendered 87t after boarding, 240 HP, full hull/air; 3.07m, skipper hits=0, watch hits=2, passive Deckhand HP=45.00; captured without striking
```

Both were a real 02 → 05 clean 42-point drive disable, landing at frame 15. The old hand case rejected the deckhand's acceptance but required a successful claim by the attacking captain at home (105 cargo, one claim, zero kills). That authority path remains tested with a genuinely wounded defender instead of an unhurt one. Same launch and keys for the new passive expectations.

The obsolete checks from `Tactics.cs` were:

```cs
Check(boarder.hp > 0 && boarder.hp < boarder.MaxHealth() && guardHits > 0, "expected live boarder under return fire");
Check(c.hp == 240 && Target.hull == 100 && Target.air == 100 && Target.mode == (yields ? Mode.Surrendered : Mode.Drifting),
      $"unexpected {Target.name} morale {Target.mode} after {W.frame-start}t");
// ...
if (hand) {
    No(boarder, "accept", Target.id);
    Do(A[0], "accept", Target.id);
    Check(Target.mode == Mode.Prize && Home.claims == 1 && A.All(h => h.kills == 0), "unexpected fight or no claim");
    result += "; captured without striking";
}
```
