# Solo launch safety — Flight Test

**No unintended reset reproduced.** An ordinary launch restored the selected design in Raid and Free sail. The complete banked ledger survived cancellation, leaving immediately, unrelated input, and an unchanged dock. A bank is not an in-space checkpoint. On the protocol-only `fresh:true` path the old bank still survives leaving or a rejected dock, but the first successful dock replaces that design’s primary record. A valid explicit fresh launch did not require a second confirmation at port. No statement about backup recovery is implied.

## Messages and action boundary

- Flight `Playtest/src/flight.js` (`modeSelect`, `hint`, `launch`) uses **Set sail**, not a choice between loading and resetting. **Free sail / No raiders** controls encounters only. The ordinary wallet showed the loaded balance, but the initial toast showed controls, not a load acknowledgement.
- `Playtest/Host/Bridge.cs` (`StartRun`, `Save`, `Close`, `Dispatch`) reads `fresh` on start and saves only at port. `Unity/Assets/Scripts/Session/SoloSlot.cs` (`Load`, `SaveAtPort`) distinguishes ignoring the baseline in memory from committing a replacement. `Instruments.Press` also routes the primary action to docking when Anchorage is selected. In the explicit test the old 8,302 cr became 250 cr at that dock, not at launch. The first advice actually encouraged docking without warning about replacement.
- Unity **source inspection only**: `Unity/Assets/Scripts/Client/Flight.cs:59,83–84` passes `false` and checks docking before saving. `CanvasHud.cs:77,79` shows **Solo loadouts save at port / F1 for controls** and **SET SAIL**; no fresh choice. Neither live Unity nor browser rendering was tested.
- `README.md` under **What is saved** says “contract progress.” `Ledger.Capture`/`Load` in `Session/Codec.cs` store the accepted contract, not its progress counter. Flight’s `recoveryHint` describes this distinction correctly.

**Suggested wording:** “Set sail — loads this hull’s last port save, if any.” On successful load: “Hull 02 · port save loaded.” If fresh play is exposed, keep it separate and default-off: “Start fresh on hull 02? Docking will replace this hull’s port save. Leave before docking to keep it.” Do not label Free sail as fresh.

## Execution

`python -B Tests/StartFresh/run.py` exited **0**, build clean. `python -B Tests/StartFresh/run.py --strict-labels` exited **1** on the same four diagnostics, with identical behavioral results. The menu and HUD ran in a mocked Node VM; the offline C# Bridge consumed their actual commands and returned its actual frames. Storage was private and disposable. See `Tests/StartFresh/README.md` for boundaries.

```text
PASS normal and explicit fresh on missing slots start undocked at defaults; immediate leave creates no bank
MENU Solo: "Set sail" — "Solo equipment saves at port.  F1 opens the field guide."
WATERS Raid Rival captains / Free sail No raiders
WARN No explicit Fresh start control found. Free sail selects no raiders, not a reset.
WARN Solo launch does not explain automatic loading of the selected hull’s last port save.
PASS Cancel during preparation and after sending start but before first world: bank unchanged
LOAD 2: fresh=omitted, wallet="8302 cr  ·  0 hold", toast="O  dock    ·    N  ore    ·    Enter  set course    ·    F1  guide"
WARN No normal-load acknowledgement on the first frame; the wallet does show the banked credits.
PAUSE "Solo simulation paused. Loadouts save at Anchorage." / "Leave voyage"
PASS 8 menu launches: all hulls × Free sail/Raid load full ledger; immediate leave, keys, dock, pause and leave preserve all bank contents
PASS restored hull 02: P → Space dock, F undock, extra keys and leave kept the bank
PASS fresh:false / omitted restore; non-start fresh, relaunch and invalid starts cannot reset; explicit fresh + leave or denied dock remains reversible
FRESH 2: 8302 → 250 cr on Home + primary dock; pre-dock text: "W / S throttle   ·   A / D steer   ·   Q / E climb O to dock at Anchorage for your first iron contract."
WARN Protocol fresh:true has no first-frame warning that the next successful dock replaces this design’s bank.
PASS only a successful fresh dock replaced the selected design; full reset survived normal reload on every hull
PASS safety checks; 4 label warnings
```
