# Lookout acceptance

Current build: `node Playtest/qa/screen.mjs http://127.0.0.1:39177/ --focus --strict` with a **dedicated, disposable** QA server, or pass `Evidence/Builds/Stage-K` instead of the URL to run the stage’s executable on a fresh save. Both exercise the K panel, record under `Evidence/ScreenQA` and additionally require the displayed 14 s duration. Omit `--focus` to exercise all ammunition, lockout and resupply instead. Run serially. Historical reference below.

## Frozen Stage-H reference

From `D:/space pirates` run `node Playtest/qa/screen.mjs --stage-h` serially. Add `--strict` to fail on HUD discrepancies too. This mode takes no server URL. It checks that loopback port 39427 is free, makes a fresh copy of `Evidence/Builds/Stage-H` inside a new `Evidence/ScreenQA/<run>/temp`, verifies its Flight manifest and DLL, and launches its own `dotnet SolarCutthroats.dll --site <absolute copied Flight> --no-browser --port 39427 --saves <new run>/saves`. It waits for that child's banner, stops only that child, and removes the temporary copy. Each run records candidate hashes, input timestamps, paired visible HUDs, JPEGs and errors. `screen.json` is written even on failure.

Chrome (`GAME_BROWSER` override), two separate contexts, Lean 960×600, Sound off, audio input/output disabled. No voice, gameplay hooks, injected state, save edits, time acceleration or packet access. The browser only reads rendered HUD text and captures screenshots. Sight comparisons decode saved JPEGs in a blank tab after both players leave.

## Manual route

1. Host a private Free sail Keelwing with three hands. Join in a separate Secondhand Ghost. Lock one another with **T**. At the helm **L** must not spend a charge. Open **K → Take lookout**; **Intercept / L** appears only on watch. If **F** currently says Chart, use it and verify Chart, then return to **K** and wait for **Mark target**.
2. **F** must log the named ship marked with lead assist; **Space** fires point defence (one round, rival at 91% hull). The old packaged audit expected a “14 s” label. This panel uses **Mark target F**. Record any duration label separately; neither the mark's exact lifetime nor an accuracy improvement is established by a stationary test.
3. Fire the rival's **4** cannon inside a lookout **L** field and again after expiry. Check deflection vs hull damage from the same battery, range and section, with ammo spent on both shots. During recharge **K** must show a countdown instead of a clickable flare. An early **L** cannot spend stock. Click the returned **Intercept / L** button, then bracket the next re-arm using real **L** attempts. Times measure key/click input, not simulation ticks.
4. Rival returns to helm, chooses **K → Ion drive**, fires the lance after expiry and boards with **B**. Keep the lookout's **K** open for the change to **F Sidearm** and **Space Repel boarder**. Confirm 240 → 191 → 141 HP on both HUDs, then medbay and ship controls restored with ship stock unchanged. Hired hands may finish the duel.

`node Tests/ScreenQA/audit.mjs "Evidence/ScreenQA/<run>" [--strict]` rechecks a focused capture offline. Exit 0 means mechanics passed, 1 is an assertion or execution failure, 2 means mechanics passed but strict HUD review found discrepancies. Check `report.issues` even on exit 0. The legacy packaged route and its full weapons/resupply audit remain separate; do not replay those captures as focused Stage-H runs.
