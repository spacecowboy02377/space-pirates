# Lookout and interception — Flight browser regression

Run from `D:/space pirates` with the existing `Playtest/node_modules/playwright-core` and Chrome (`GAME_BROWSER` overrides the executable). No build, install, account, real player save, or audio device is needed.

```sh
node Playtest/qa/screen.mjs
node Playtest/qa/screen.mjs 'Builds/Milestones/Flight-03/Builds/Playtest/Flight' --strict
node --test Tests/Lookout/player.test.mjs
```

- Default: read the packaged Flight-03 site and adjacent `SolarCutthroats.exe` in place. A different local package root, player directory or its `Flight/` site can be passed instead. The directory must be under this project, not the shared build or Unity tree. The runner starts its own player on `127.0.0.1:39422` with `--no-browser`, an explicit `--site` and a new disposable `--saves` under the printed evidence directory. A busy port is an error; no fallback. It stops only that child.
- For a separately staged **disposable QA player** that you own and launched with fresh saves, use `node Playtest/qa/screen.mjs http://127.0.0.1:39422/` (or its actual dedicated loopback port). URL mode neither starts nor stops that player. Do not use a live game. Ports 39175 and 39180 are rejected. The private match uses a separate OS-selected TCP port and a fresh code, not recorded in the proof.
- Two independent headless 960×600 Lean contexts, Sound off. No voice input, audio output, modified bundle, time acceleration, game API, debugger, network packet inspection or direct state reads. All gameplay uses normal keyboard or mouse input. Allow about 100 s, including the real 32 s port lock. Run serially.
- Each run prints a new `Evidence/Lookout/<run>` directory containing `screen.json` and compact JPEGs. `events` records monotonic input timestamps in ms. `frames` contains paired, visible HUD observations; `times` measures the interval from the relevant deployment to each input, not simulation ticks. `rearm` brackets the first accepted keypress after repeated denials. Client delivery, UI refresh and render latency preclude frame-exact timing.
- Exit **0** = gameplay assertions passed (read `report.issues` for UI findings); **1** = launch, browser, evidence or gameplay failure. Add `--strict` to also return **2** when a monitored visual discrepancy remains. Replay a captured run without launching anything: `node Tests/Lookout/audit.mjs "Evidence/Lookout/<run>" [--strict]`. The replay consumes the recorded HUD/visual metrics and checks the referenced JPEG files. `sights.mjs` uses the now-blank host tab after both players leave to compare the actual saved sight crops; no scripts run against the game's renderer. Verify flagged images by eye when changing the HUD layout or artwork.

## Play sequence and limits

1. Beacon hosts a three-hand Free sail Keelwing. Rook captains a separate Secondhand Ghost. Lock each other with **T**. Try **L** at the helm, then **5**, **K**, **F** to mark and **Space** for point defence. Check the displayed 14 s offer, accepted mark and lead-assist event, ammunition and actual hull hit. The clients are stationary; this does not measure an accuracy improvement or prove the mark's exact lifetime.
2. **L** opens a 3.6 s field. From the rival's **4** battery fire a cannon inside it, then retry **L** after expiry and shoot the same hull from the same range, battery, aim and round. Compare both hulls, shot logs, ammunition and images. Redeploy by clicking **K → Intercept**. Cycle **X** for missile, repeater and solar laser; require a fresh deflection for each, including a late laser. Probe rearm with **L**, cycle lookouts, exhaust all six charges, and retry after cooldown with none left.
3. **1**, then **O** before and after the port lock. Check actual resupply, cast off, and spend another charge. Once the screen and grace have expired, Rook chooses **K → Ion drive**, fires the lance and boards with **B**. Stay on watch: **F** and then **Space** must damage Rook at the same HP on both HUDs, not spend ship ammo or hit the enemy ship. Continue until medbay and restoration of the watch controls. Hired hands can help finish the fight; the last blow is not assigned to the test player.

The baseline report and screenshots are under `Evidence/Lookout/`. The default deliberately distinguishes rule outcomes from visual guidance, so a bad prompt never prevents later scenarios from running.
