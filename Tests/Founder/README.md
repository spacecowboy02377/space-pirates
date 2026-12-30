# Founder — private Flight loss audit

From `D:/space pirates`, with the existing Node, Playwright Core and Chrome:

```sh
node Playtest/qa/founder.mjs
node Tests/Founder/verify.mjs                 # recheck latest run, entirely offline
node Tests/Founder/verify.mjs run-…           # or pass the printed run folder name
node --test Tests/Founder/controls.test.mjs   # reject damaged copies of a real recording
```

Allow about five minutes. The launcher pins the Stage-J EXE, DLL, Flight JavaScript, HTML and CSS hashes, refuses a busy `127.0.0.1:39454`, and waits for its **own** `SolarCutthroats.exe --no-browser --port 39454 --saves <absolute new Evidence/Founder/run-…/saves>` banner. It never attaches to another game. Each run makes two fresh browser contexts (1152×720, Lean, sound off, audio input/output disabled). Both use Free sail, three hands, a new random match code and an ephemeral TCP port. The private host is the game's normal Direct listener; the sole joiner specifies `127.0.0.1`. Browser requests outside the local Flight origin are blocked. No microphone permissions, camera hooks, injected script bundles, debug commands, save seeding or clock changes.

## Manual reproduction

1. Host as **Argo / Keelwing (02)**. Join as **Dusk / Secondhand Ghost (24)**, **Captain a rival ship**. Both captains open **H**, click **Repair watch** until it says **Standby**, close **H** and stay at spawn. No volley orders. Use **T** to lock the other ship, **4** to man the facing cannon. Confirm **Hull**, wait for the wind/lead solution and **Ready** before pressing **Space** once per shot. A new rival initially has protection.
2. **Split:** Argo fires one shot. Dusk presses **2**, **R** and waits for hands free; **1** to helm. Wait for the seal and full cabin pressure, then inspect **H**. The −24 outer skin remains. Close **H**. Argo fires four more times, waiting for each reload. Verify Dusk is disabled before splitting. In the loss dialog wait for **Relaunch** to enable and click it. Both use **F1 → Voyage log** and scroll down, then close the panel.
3. **Single leak:** Dusk returns fire from the replacement ship. Argo checks **H** for just one open hull hole and leaves it alone. No extra shots. Watch the cabin reach zero, the reserve deadline pass the seal time and air finally run out. Repeat relaunch and the two log checks. Do not bank Argo's first salvage before this exchange: it tests whether a loaded hold is lost and how much survives.
4. Both captains press **O** to bank at Anchorage, then **O** to cast off. Check both Voyage logs. Argo should not be paid for the salvage lost with the original ship. Dusk should have banked the quarter-share of the loaded wreck, rather than receiving the full value of a capture.
5. **Last leak after a patch:** Argo fires two rounds at Dusk's fresh hull. Dusk checks **H** for two leaks, closes the panel, takes **2** and presses **R** exactly once. Return to **1** when the robot takes over. **H** should show one air leak and one exposed outer skin when the seal finishes. Stop there. Wait for air loss, relaunch, check both logs and repeat the two docking actions. Both captains hold **W** to sail, then **C** to brake. End the hosted match from Options. The script verifies the two menus, closes only its own child and checks for an empty disposable save folder.

## Evidence model

`PASS` covers the loss, awards and return-to-play flow. The verifier reports non-blocking display contradictions separately under `hudWarnings`. See the [recorded Stage-J results](../../Evidence/Founder/report.md).

`match.json` records menu settings, subsequent controls, visible HUD text with monotonic milliseconds, PNG names, errors and shutdown. The supplemental `trace` is a passive Playwright listener on **received** Flight text frames; no writes, camera inspection or credentials. It retains deduplicated event stamps from each crew and selected local-ship samples on changes, near zero and approximately once a second. All gameplay decisions use visible UI only. Screenshots follow HUD reads; do not assign simulation ticks to a PNG. The shared clock runs at 30 Hz; a remote client may skip ticks. Use the embedded event frame, not packet arrival time, for an impact or loss. The breach frame already drains gas; inclusive steps = loss frame − breach frame + 1. Displayed structure, air and kPa are rounded upward.

For the last case, count one leak from the first impact through loss and one additional leak from the second impact **through the seal tick**, inclusive. This accounts for the order of damage, air debit and robot completion without assuming an exact walk time or a specific frame rate. `verify.mjs` checks the individual wound IDs, unassigned final leak, robot handoff, raw and displayed health, scores, salvage receipts and both clients' event frames. `controls.test.mjs` changes copies in memory only; it never writes to a recording or a running game.
