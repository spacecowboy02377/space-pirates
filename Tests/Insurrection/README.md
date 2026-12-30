# Insurrection · four-player Flight replay

Run **one** of these from `D:/space pirates` in Git Bash. The default is the released Stage-Q, not a source build. Point the other forms at any fresh local Flight package with the current rules and controls.

```sh
node Playtest/qa/insurrection.mjs
node Playtest/qa/insurrection.mjs --stage Q
node Playtest/qa/insurrection.mjs --release 'D:/space pirates/Evidence/Builds/Stage-Q'
node Playtest/qa/insurrection.mjs --exe 'D:/space pirates/Evidence/Builds/Stage-Q/SolarCutthroats.exe'
```

Requires installed Node, the project's `Playtest/node_modules/playwright-core`, Chrome (`GAME_BROWSER` may specify its executable), the .NET 8 SDK and the package's runtime. No installs or game builds. Leave **127.0.0.1:39519 and :39520** free. There is no attach, external URL, port override, save import, single-player substitute or degraded mode.

## Isolation and proof

- Each invocation makes a new `Evidence/Insurrection/run-…/`. The selected `SolarCutthroats.exe --no-browser --port 39519 --saves <absolute new run directory>/saves` serves Flight. Its startup banner and every browser's actual HTML, JS and CSS must agree with that package. Package hashes are checked again on exit.
- **Do not click Host match:** this build's normal host listens on all interfaces. `Match.cs` uses the project's `Wire` loopback listener seam instead. It compiles only the small test host in that run's private scratch with local-only restore. Its copy of the candidate rules DLL must have the same SHA-256. The only private binding is the listener, not a gameplay patch. The candidate's `Wire`, `GameSession`, guest admissions, order handling and real-time ticks run normally. An idle host occupies a separate vessel; it never joins either fight. This is not a test of the retail LAN-host button.
- Four distinct, muted, Lean, headless Chrome contexts join using the visible controls. They are automated **human-player seats**, not volunteers, bots or relief. Inputs are real key presses and clicks. Passive observations reconcile placards, all visible Crew rosters, outbound controls, admitted TCP peers, server orders and before/after state. No injected orders, altered HP, teleports, diagnostic commands, saved players or voice input. The code is temporary and never photographed.
- On success all four use **Esc → Leave voyage**. The runner checks four idle clients, four disconnects, zero guests, no saves, closed browser/children and both loopback ports free. Evidence is never recycled. A failure keeps its diagnostics and exits nonzero; do not count that directory as a pass.

Open the printed `proof/replay.html` locally next to its PNGs. Choose a checkpoint or use **← / →**, switch cameras, and click the picture for full size. The replay is a synchronized checkpoint viewer, not video: the four-person table and controls come from `match.json`. The 39 images cover 17 checkpoints; not every camera was photographed at every step. Complete input records, timings, release hashes and exit status are in the JSON. Visual quality is a separate review, not certified by successful combat.

```sh
# Without an ID verify inspects the newest run, even if it failed. No automatic fallback.
node Tests/Insurrection/verify.mjs
id=run-2026-12-29T13-07-48-665Z-UqYzK8  # or the new run ID printed above
node Tests/Insurrection/verify.mjs "$id"     # offline state, controls, HP, ranks, orders, PNG hashes, cleanup
node Tests/Insurrection/check.mjs "$id"      # unit and negative tests; changes only in-memory copies
node Tests/Insurrection/view.test.mjs "$id"  # offline Chrome, all images, arrow keys, narrow layout
```

[Stage-Q findings](../../Evidence/Insurrection/Stage-Q.md) · [Historical Stage-J report](../../Evidence/Insurrection/report.md). The old report's explicit run IDs still load the archived, offline-only `verify-stage-j.mjs` through `verify.mjs`. New evidence never uses the old checks.

## Reproduce in the private match

1. Select Keelwing 02, four hands, Free sail in the setup menu (do not launch solo). **Join** the private match as Gale with **Captain a rival ship**. Enter the ship number actually displayed in Gale's HUD for **Join by ship number** as Rook, Vale, then Pip. Confirm Captain / Officer / Officer / Deckhand. Open **J** on all four. Rook tries **1** and cannot steer. Move Pip right briefly with **D**. Read each actual `P<number> Name` placard: IDs, roster order and world-space name positions must not be assumed.
2. Rook clicks **Raise mutiny**, then Gale's hostile row. **F** from below must fail across the hatch without a strike. Vale also raises mutiny. Rook presses **3** to reach the top deck. Select enemies explicitly: Rook ↔ Gale and Pip ↔ Vale. Pip presses **Space** on Vale, Gale clicks **Sidearm** on Rook, Rook presses **F** on Gale. Close **J** on both upper cameras for `04-sight`, then reopen. Wait for the selected target's updated HP *and* in-range **Ready** before each shot. Seven more **F** shots kill Gale. Rook becomes captain without disconnecting anyone.
3. At zero HP Crew closes. Try **J**, **Space** on Gale; neither sends an action. Reopen Crew after automatic recovery at 120 HP. Gale is a deckhand and **1** must fail. Select the same ore with **N** in all views. Gale's **Enter** must show the captain-only denial and leave navigation idle. Rook's **Enter** must engage the pilot, move all four at least 25 m closer, then stop within mining range.
4. Vale raises a new mutiny alone. Press **3**, select Rook by placard, and exchange target selections. Vale's **F** wounds Rook (166 → 134 HP). Move Gale left with **A** to the opposite side of the lower grating. Vale presses **2**, selects the **farther** Gale instead of nearer Pip and fires **F**. Both defenders select Vale. Gale, Pip and Gale press **Space** in turn; Vale reaches zero, then returns as officer at 160 HP. Verify **1** still fails for Vale, Rook retains the helm and no hostile team remains. Leave all voyages.
