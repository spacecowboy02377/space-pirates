# DefendWatch — shared-rule replay

From the project root with Python and the installed .NET 8 SDK:

```sh
python -B Tests/DefendWatch/check.py DefendWatch BoardBalance Repel
python -B Tests/DefendWatch/check.py
python -B Tests/DefendWatch/check.py --compare DefendWatch BoardBalance Repel
```

The middle command also exercises FirstWatch, Simulation, Session, full Trials and WatchFix's current audit roster. Append `--record NEW-NAME` to save logs and input hashes to a **new** folder under `Evidence/DefendWatch`; existing evidence is never replaced. By default logs are transient. All compiles use fresh copies, offline restores, private caches and a different `--artifacts-path` per lane and suite. No renderer, server or save required.

`--compare` requires the exact historical hunk context. It reconstructs both Watch versions **inside the sandbox only**, holding all other files fixed. It returns nonzero on any failed suite: the original lane should fail the new defender tests. The current BoardBalance assertions are used in both lanes. See [the prior expectations](../../Evidence/DefendWatch/BoardBalance-before.md) for the previous pair.

- `Program.cs` uses the existing `BoardBalance/Match.cs` orders for early takedowns, wounds, settlement authority, an outgoing gunner's cooldown and an incapacitated captain/officer/deckhand. No editing HP, timers, positions or equipment; suit depletion precedes transfer to the caretaker.
- `Prize.cs` plays a fresh Raid with `Instruments`, including the real course pilot, default target, F binding, terms, cargo and the visible hand-and-prize appointment row. It models `Playtest/qa/prize.mjs`'s 420 ms wait and 745 ms cadence, not Chrome scheduling. The extra 333 ms on acceptance runs is a stress input, not a measured screenshot time.
- `Repel` uses the unchanged source cases against this snapshot, not that suite's historic frozen objects. `BoardBalance` uses `--strict`. For WatchAudit and WatchFix, `check.py` reuses WatchFix's own bound-row helper and case selection. Their saved text is compact counts and any failures; the result digest is over full UTF-8 stdout with LF newlines, including JSON traces.
