# ReadablePilot — compact identity at capacity

Run serially from `D:/space pirates` in Git Bash:

```sh
node Tests/ReadablePilot/run.mjs --compare
node Tests/ReadablePilot/run.mjs
```

`--compare` checks the **known failure** in the staged presenter AND the private counterexample policy. Plain mode is the actual acceptance gate: exit 1 for any misdirected action, cross-target click or layout failure. Set `READABLE_STAGE=Evidence/Builds/Stage-X` to test another **existing** stage with DLL, portable PDB and `Flight/fonts`. A comparison is not a passing game build. Script and prerequisite errors also fail the run.

The installed .NET 8 F# Interactive reads Stage-P's `SolarCutthroats.dll` as a library. No compilation of game sources, service, save, player executable or Unity project launch. Node uses the available Playtest `playwright-core` and Chrome (`GAME_BROWSER` overrides the executable) in offline, GPU/WebGL-disabled mode. The HTML game subtree, stylesheet and unbundled `hud.js` are from `Playtest/src`, with the local Flight fonts inlined. Only `Readout.paint` runs. No external assets, renderer, audio or sockets. The browser tests actual pointer and DOM behavior; `Instruments.Press` and resulting world changes are exercised separately against the same row keys, not over a running bridge.

## Coverage

- Four 12-ship groups, each all one design. Every chart contact must carry the full public ID and agree with the selected row, header, named course and actual pilot destination. Reject a thirteenth launch. Quote every stock item and contract, and each of the 32 deposits. Plot each leg, lock a ship without replanning, then replot. The forecast must identify the plotted deposit, the selected quote must identify the lock, and an intercept must remove the old forecast. This checks identity, not ETA accuracy.
- Generate five-digit hull IDs through real watch-toggle events, damage and 12 real relaunches. Equalize distances in the fixture. Exercise surrender, captures, two simultaneously unassigned prizes, three escorts, promotion, recall, order, release, port, rivals and ore. Compare the actual escort/order fields, not just the caption. Static controls include 66 fresh vessel locks (11 from the separate synthetic boundary case) and 36 fleet orders plus releases.
- A full crew uses `GameSession.Clean` on overlength accented Latin, Greek, Cyrillic, Chinese, Japanese, Korean, Hebrew, Arabic and wide Latin input. Six-digit hand IDs are fixture inputs. Separate **synthetic** pressure cases assign long hull names and IDs up to `Int32.MaxValue`. Live designs have fixed names; this is not evidence of a rename feature or serial exhaustion in normal play. The test also controls booth coordinates, damage and equal-range poses; `World.Leave` without a reservation models an expired caretaker, not network vacancy timing.
- At 800×500, 960×540, 1280×720, and 1920×1080, scroll each row into view, check complete ID ranges and text bounds, selection, and hit-test each enabled row's centre. Partially visible rows at a scroll edge are allowed if reachable in full. Font fallback depends on the machine. No assertion about unseen Unicode glyphs, mobile layouts or native UI.

## Defect and narrow policy

A **drawn action can change destination**. In the 12-Ghost fixture, let the selected hull dock, be destroyed, or be retired at capacity. Trigger the old row without a new view, then repeat with a refreshed view between draw and dispatch. The staged behavior:

| Drawn button | Change | Actual effect |
| --- | --- | --- |
| Sail to #34 | #34 docks | flagship sails to #35 |
| Order #35 → #34 | #34 docks | #35 goes to #36 |
| Board #34 | #34 splits | board #35 instead |
| Order #10073 → #10071 | #10071 retired | #10073 goes to #10081 |

`Instruments.Select` replaces an invalid lock with `Nearest()`. `Panels.Fill` / `Crew` emit `course`, `board`, or `command:<escort>` without the advertised destination. `Press` therefore uses the replacement lock. In `Readout.showPanel`, the unchanged key reuses the existing button: a mouse-down on the old caption and mouse-up on the new caption still produce one click. The disappearance itself, or finding a new nearest lock, is not the bug.

**Parent integration only:** keep the current ID-first labels and name budgets. Bind *drawn* Sail, outbound Board and Order/Recall to their displayed lock (and keep the escort ID), e.g. `course:<lock>`, `board:<lock>`, `command:<escort>:<lock>`; a changed intent must also change DOM key. After reselecting at dispatch, reject stale/malformed bindings rather than substituting a different hull. Preserve explicit fresh keyboard shortcuts, return/withdraw, ID-bound releases and the existing two-ID promotion check. Do not parse names or rely on row positions. Check any QA selectors that match the old literal keys. No shared changes are applied here.

The private trial checks the captured tuple against a newly eligible row before calling the real presenter. It repeats each rejected action with fresh consent, which must succeed. Independently, the browser trial changes only the tested row key to include the destination, exercising the existing replacement behavior and unchanged-key controls. Neither trial is a production patch.

## Evidence

`Evidence/ReadablePilot/report.json` records staged input hashes, any current Session/Simulation source hashes absent from its PDB, action traces, pointer clicks and per-view geometry. `readout.json` records the actual options, lock, price/forecast and ship orders. See `before-replacement.png` and `swap-replacement.png` for the exact changed recipient/destination pair. All temporary data is scoped to an isolated child of this evidence directory and removed. Reruns replace only this fixture's reports and captures.
