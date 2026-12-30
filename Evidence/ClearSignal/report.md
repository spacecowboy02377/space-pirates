# ClearSignal · feedback after retry

**Integrated.** Live sources passed 20/20 cases and the event matcher passed 11/11 reference probes. The separate JS rail suite passed 3/3. Reproduce with `python -B Tests/ClearSignal/run.py` and `node --test Tests/ClearSignal/rail.test.mjs`.

Flight and Unity receive the same dated refusal. The authority includes the last event ID, operator, target, and hull in post-admission denials for actions with a confirming event. A later success for that same action can clear the notice; a prior event or unrelated system warning cannot. A clear advances the UI notice revision just like a new warning, so tests check the host result or an actual `Denied` packet, not just a changed revision. The action feed uses crew IDs to disambiguate namesakes and distinguishes base pay from personal pay.

## Original reproduction · 77

`python -B Tests/ClearSignal/run.py` · offline .NET 8 · [9 pass, 7 fail](results.log), exit 1.

- Retry a guest purchase/signature, or buy a sidearm after promotion: old refusals persist. Change decks and hit: both attackers retain the warning (`Instruments.Attack`).
- After mutiny, refuse the demoted host’s dock, then dock as guest captain: host stays warned. Conversely, an earlier service snapshot clears a newer cast-off denial (`GameSession:126,145`). Cargo paid once; Voyage log correct.
- `hud.js:66` and `CanvasHud.cs:122` print identical rows for different actors. Label existing rows by ID and dock amount as base; preserve `ShipLog` text.

[Sample](../../Tests/ClearSignal/Sample.cs): 11 checks passed, not integrated. Carry refusal-time event ID with text-only denials. Dismiss only matching, unsuperseded warnings; never add success toasts or clear system alerts.
