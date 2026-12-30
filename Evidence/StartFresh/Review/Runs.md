# StartFresh — recorded runs

Commands run from the game root. The four normal runs below are unedited apart from line endings and exterior whitespace. The only copy trial is opt-in. The final block is a deliberately broken negative control.

## Current · behavior

`python -B Tests/StartFresh/run.py` → **exit 0**

```text
0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:03.72
OFFLINE Chromium 159.0.8154.113 — CURRENT sources
MENU Solo: "Set sail" — "Solo equipment saves at port.  F1 opens the field guide."
PASS Raid Rival captains / Free sail No raiders; no destructive reset control
NEW 2: fresh=omitted, wallet="250 cr  ·  0 hold", toast="", notice="", status=""
PASS 8 empty-slot menu launches plus ordinary/explicit starts: all undocked at defaults; immediate leave creates no bank
PASS Cancel while preparing and after start before first world: no late launch, bank unchanged
LOADED 2: fresh=omitted, wallet="8302 cr  ·  0 hold", toast="", notice="", status=""
PAUSE "Solo simulation paused. Loadouts save at Anchorage." / "Leave voyage"
PASS 8 saved menu launches: all hulls × Free sail/Raid load full ledger; keys, dock, pause, resume and leave preserve all bank contents
PASS restored hull 02: P → Space dock, F undock, extra keys and leave kept the bank
DENIED Solo design 05 is already in use. Leave the other voyage or choose another ship.
INFO After switching from the denied 05 to 02, before retry: "Solo design 05 is already in use. Leave the other voyage or choose another ship."
PASS occupied 05 rejects ordinary and explicit launch; another hull works; retry after release restores 05
RECOVERY 10: fresh=omitted, wallet="8310 cr  ·  0 hold", toast="Recovered solo design 10 from backup.", notice="Recovered solo design 10 from backup.", status=""
PASS missing primary repaired from its backup; recovery takes priority over ordinary load copy
PASS fresh:false / omitted restore; non-start fresh, relaunch and invalid starts cannot reset; explicit fresh + leave or denied dock remains reversible
EXPLICIT 2: fresh=true, wallet="250 cr  ·  0 hold", toast="", notice="", status=""
FRESH 2: 8302 → 250 cr on Home + primary dock
PASS only an accepted fresh dock replaced its design; old backup retained; normal reload of a banked default ledger on every hull
WARN Solo launch should explain that it automatically loads this hull’s last port save, if any. (1 observed; first Solo: "Solo equipment saves at port.  F1 opens the field guide.")
WARN Missing first-frame acknowledgement that this hull has no port save yet. (8 observed; first hull 2, Free sail: "")
WARN Missing first-frame confirmation that this hull’s port save loaded. (15 observed; first hull 2, Free sail: "")
WARN Protocol fresh:true needs a first-frame warning that docking replaces this hull’s port save. (4 observed; first hull 2, Free sail: "")
PASS safety checks; 4 label warnings
```

## Current · strict

`python -B Tests/StartFresh/run.py --strict-labels` → **exit 1**

```text
0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:04.25
OFFLINE Chromium 159.0.8154.113 — CURRENT sources
MENU Solo: "Set sail" — "Solo equipment saves at port.  F1 opens the field guide."
PASS Raid Rival captains / Free sail No raiders; no destructive reset control
NEW 2: fresh=omitted, wallet="250 cr  ·  0 hold", toast="", notice="", status=""
PASS 8 empty-slot menu launches plus ordinary/explicit starts: all undocked at defaults; immediate leave creates no bank
PASS Cancel while preparing and after start before first world: no late launch, bank unchanged
LOADED 2: fresh=omitted, wallet="8302 cr  ·  0 hold", toast="", notice="", status=""
PAUSE "Solo simulation paused. Loadouts save at Anchorage." / "Leave voyage"
PASS 8 saved menu launches: all hulls × Free sail/Raid load full ledger; keys, dock, pause, resume and leave preserve all bank contents
PASS restored hull 02: P → Space dock, F undock, extra keys and leave kept the bank
DENIED Solo design 05 is already in use. Leave the other voyage or choose another ship.
INFO After switching from the denied 05 to 02, before retry: "Solo design 05 is already in use. Leave the other voyage or choose another ship."
PASS occupied 05 rejects ordinary and explicit launch; another hull works; retry after release restores 05
RECOVERY 10: fresh=omitted, wallet="8310 cr  ·  0 hold", toast="Recovered solo design 10 from backup.", notice="Recovered solo design 10 from backup.", status=""
PASS missing primary repaired from its backup; recovery takes priority over ordinary load copy
PASS fresh:false / omitted restore; non-start fresh, relaunch and invalid starts cannot reset; explicit fresh + leave or denied dock remains reversible
EXPLICIT 2: fresh=true, wallet="250 cr  ·  0 hold", toast="", notice="", status=""
FRESH 2: 8302 → 250 cr on Home + primary dock
PASS only an accepted fresh dock replaced its design; old backup retained; normal reload of a banked default ledger on every hull
WARN Solo launch should explain that it automatically loads this hull’s last port save, if any. (1 observed; first Solo: "Solo equipment saves at port.  F1 opens the field guide.")
WARN Missing first-frame acknowledgement that this hull has no port save yet. (8 observed; first hull 2, Free sail: "")
WARN Missing first-frame confirmation that this hull’s port save loaded. (15 observed; first hull 2, Free sail: "")
WARN Protocol fresh:true needs a first-frame warning that docking replaces this hull’s port save. (4 observed; first hull 2, Free sail: "")
PASS safety checks; 4 label warnings
```

## Temporary proposal · strict

`python -B Tests/StartFresh/run.py --proposal --strict-labels` → **exit 0**

```text
0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:03.08
OFFLINE Chromium 159.0.8154.113 — PROPOSAL (temporary copies only)
MENU Solo: "Set sail" — "Auto-loads this hull’s last port save, if any. F1: guide."
PASS Raid Rival captains / Free sail No raiders; no destructive reset control
NEW 2: fresh=omitted, wallet="250 cr  ·  0 hold", toast="Hull 02 · No port save yet. Dock to save.", notice="Hull 02 · No port save yet. Dock to save.", status=""
PASS 8 empty-slot menu launches plus ordinary/explicit starts: all undocked at defaults; immediate leave creates no bank
PASS Cancel while preparing and after start before first world: no late launch, bank unchanged
LOADED 2: fresh=omitted, wallet="8302 cr  ·  0 hold", toast="Hull 02 · Port save loaded.", notice="Hull 02 · Port save loaded.", status=""
PAUSE "Solo simulation paused. Loadouts save at Anchorage." / "Leave voyage"
PASS 8 saved menu launches: all hulls × Free sail/Raid load full ledger; keys, dock, pause, resume and leave preserve all bank contents
PASS restored hull 02: P → Space dock, F undock, extra keys and leave kept the bank
DENIED Solo design 05 is already in use. Leave the other voyage or choose another ship.
INFO After switching from the denied 05 to 02, before retry: "Solo design 05 is already in use. Leave the other voyage or choose another ship."
PASS occupied 05 rejects ordinary and explicit launch; another hull works; retry after release restores 05
RECOVERY 10: fresh=omitted, wallet="8310 cr  ·  0 hold", toast="Recovered solo design 10 from backup.", notice="Recovered solo design 10 from backup.", status=""
PASS missing primary repaired from its backup; recovery takes priority over ordinary load copy
PASS fresh:false / omitted restore; non-start fresh, relaunch and invalid starts cannot reset; explicit fresh + leave or denied dock remains reversible
EXPLICIT 2: fresh=true, wallet="250 cr  ·  0 hold", toast="Hull 02 · Fresh start. Docking replaces any port save.", notice="Hull 02 · Fresh start. Docking replaces any port save.", status=""
FRESH 2: 8302 → 250 cr on Home + primary dock
PASS only an accepted fresh dock replaced its design; old backup retained; normal reload of a banked default ledger on every hull
PASS safety checks; 0 label warnings
```

## Diagnostic units

`node --test Tests/StartFresh/labels.test.mjs` → **exit 0**

```text
TAP version 13
# Subtest: the menu describes conditional, automatic, per-hull loading, not just saving
ok 1 - the menu describes conditional, automatic, per-hull loading, not just saving
  ---
  duration_ms: 2.9383
  ...
# Subtest: only a visible, successful receipt for the right hull and start type counts
ok 2 - only a visible, successful receipt for the right hull and start type counts
  ---
  duration_ms: 0.9553
  ...
# Subtest: missing guidance is not a false claim; wrong outcomes and hull IDs are
ok 3 - missing guidance is not a false claim; wrong outcomes and hull IDs are
  ---
  duration_ms: 0.7268
  ...
# Subtest: no reset affordance; Free sail and rescue are not destructive actions
ok 4 - no reset affordance; Free sail and rescue are not destructive actions
  ---
  duration_ms: 0.5386
  ...
1..4
# tests 4
# suites 0
# pass 4
# fail 0
# cancelled 0
# skipped 0
# todo 0
# duration_ms 73.16
```

## Monitored source fingerprints

SHA-256 before and after each of the three runs above that used the Bridge. All matched. These identify monitored files, not the entire project. The last entry is the original report, retained.

```text
c8dc287a316399211e89359496c8cc2614cc6b8a1c1bbb7fbfc3943aedcbf976 *Playtest/src/flight.js
912f48f9935692f1a9ce4ab367b7938bc3c8c1cd2a228b7407be0e0b102a125d *Playtest/src/index.html
97f721af5fe1fc8c6de7ed8d7de7230b4191c122a96a24118c1447965e664534 *Playtest/src/hud.js
b847f8e8e50bf6919418d49d9eb820b4a36da3904f35937f774d2f731f743b09 *Playtest/src/style.css
7d1eab023c5b96639a399d9bd47f432f18d493fc8965c59d9829a9f20c466ba3 *Playtest/Host/Bridge.cs
6bb9d4fcf5c9e1b0efb398915bde2fb7333102a0a1d76d995c2384b8b446dee1 *Unity/Assets/Scripts/Session/SoloSlot.cs
20f29f89515d0ab1b50bd51fea56e213017c2e199d4e0650a6eb6119c6a30d29 *Unity/Assets/Scripts/Session/VoyageFile.cs
546fe57c58c2227a8c94c155bb30a61873ec2c12ec771cfbaa68dac1caf84a7b *Evidence/StartFresh/Results.md
```

## Negative control · not the proposal

A disposable copy of `proposal.py` replaced only `else if(entry!=null)game.Warn(` with `else if(entry!=null)Note(`. Loaded that module for one `run.py --proposal --strict-labels` invocation. This changes the delivery channel, not the message or the ledger. **Exit 1** was intentional. The earlier control used the following HUD hash: `9fed633ccfb3c32edcd95b09c2b47dd21c98edfcaef39da42f89895a28f273c5`.

```text
NEGATIVE CONTROL: only the normal load acknowledgement uses Bridge.Note instead of game.Warn


    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:03.16
OFFLINE Chromium 159.0.8154.113 — PROPOSAL (temporary copies only)
MENU Solo: "Set sail" — "Auto-loads this hull’s last port save, if any. F1: guide."
PASS Raid Rival captains / Free sail No raiders; no destructive reset control
NEW 2: fresh=omitted, wallet="250 cr  ·  0 hold", toast="Hull 02 · No port save yet. Dock to save.", notice="Hull 02 · No port save yet. Dock to save.", status=""
PASS 8 empty-slot menu launches plus ordinary/explicit starts: all undocked at defaults; immediate leave creates no bank
PASS Cancel while preparing and after start before first world: no late launch, bank unchanged
LOADED 2: fresh=omitted, wallet="8302 cr  ·  0 hold", toast="", notice="", status="Hull 02 · Port save loaded."
PAUSE "Solo simulation paused. Loadouts save at Anchorage." / "Leave voyage"
PASS 8 saved menu launches: all hulls × Free sail/Raid load full ledger; keys, dock, pause, resume and leave preserve all bank contents
PASS restored hull 02: P → Space dock, F undock, extra keys and leave kept the bank
DENIED Solo design 05 is already in use. Leave the other voyage or choose another ship.
INFO After switching from the denied 05 to 02, before retry: "Solo design 05 is already in use. Leave the other voyage or choose another ship."
PASS occupied 05 rejects ordinary and explicit launch; another hull works; retry after release restores 05
RECOVERY 10: fresh=omitted, wallet="8310 cr  ·  0 hold", toast="Recovered solo design 10 from backup.", notice="Recovered solo design 10 from backup.", status=""
PASS missing primary repaired from its backup; recovery takes priority over ordinary load copy
PASS fresh:false / omitted restore; non-start fresh, relaunch and invalid starts cannot reset; explicit fresh + leave or denied dock remains reversible
EXPLICIT 2: fresh=true, wallet="250 cr  ·  0 hold", toast="Hull 02 · Fresh start. Docking replaces any port save.", notice="Hull 02 · Fresh start. Docking replaces any port save.", status=""
FRESH 2: 8302 → 250 cr on Home + primary dock
PASS only an accepted fresh dock replaced its design; old backup retained; normal reload of a banked default ledger on every hull
WARN Missing first-frame confirmation that this hull’s port save loaded. (15 observed; first hull 2, Free sail: "")
PASS safety checks; 1 label warnings
```
