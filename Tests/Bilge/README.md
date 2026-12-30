# Keel crawlway • Flight acceptance

From `D:/space pirates`, with the existing local Chrome (or `GAME_BROWSER`) and Playwright installation:

```sh
node Playtest/qa/bilge.mjs
```

Each run starts only `Evidence/Builds/Stage-J/SolarCutthroats.exe --no-browser --port 39452 --saves <new Evidence/Bilge/run-*/Saves>`. A busy port is an error, never permission to attach to an existing server. `flight.mjs` waits for that child's banner, uses isolated Lean / Sound off browser contexts and closes the browser and its own player. Private play uses a random match code and a separate ephemeral TCP port; the only peer address entered is `127.0.0.1`. No mic, packet inspection, hooks, edited saves, clock overrides or changes to the built site.

## Reproduce by hand

1. Host Free sail with three hands on **Secondhand Ghost (24)**. Join from a second window as a rival captain on **Keelwing (02)**. Keep both vessels stationary. On Ghost, set **H → Repair watch → Standby**, then **2** for the lower deck.
2. On Keelwing use **T**, **4** (Starboard 1), **K → Keel → Solar laser**, close K and wait for a wind/lead solution. **Space** once, no trim or volley. Check both logs for a keel impact; a selected target section by itself is not proof. On Ghost **H** shows `Keel −17 / Air leak` and `6 EVA OK`. Close H; **R** from below automatically routes to Keel EVA, rather than rejecting the input. Check the suit falls, wait for hands free, then press **1**. The exterior robot should restore all structure.
3. Select Anchorage on the chart. Wait out combat lockout until `Neutral port`, then **O**, **G**, **W** to the armourer and **A** to the shipwright. Buy **Keel crawlway 0** for **155 cr**. Check level 1, `Fitted`, 95 cr and no second buy action. **O** casts off.
4. Repeat the exact shot after reacquiring Ghost and waiting out protection. Same lower deck, same **R** input: the recommendation now says `crawlway`. Deployment stays below with 30 s of suit air. Return to the helm at hands free. The leak should seal while structure stays at 83%; **2**, **H** shows the same wound as `Outer skin`. **R** still goes outside for that remaining job. At full structure, verify reserve air has not regenerated. Close H, hold **W** to move at least 150 m from Anchorage, then **C**, **P** to return. Inside 90 m, dock and revisit the shipwright to confirm the same hull is still fitted.
5. Private matches do not use solo saves. In a separate fresh solo Free sail voyage on 24, buy the same upgrade, cast off, dock and leave. In another clean browser context launch solo 24 again. Verify the restored 95 cr balance and the shipwright's non-purchasable `Keel crawlway 1 / Fitted` row.

`bilge.json` and numbered PNGs in the printed run directory are the evidence. For an optional one-page comparison, use `python -B Tests/Bilge/proof.py run-XXXXXX` (give the actual folder name; needs Pillow 10.1+). This reads the passing report and original frames, and writes `comparison.png` beside them. The browser test does not depend on Python.

Times use the captain's monotonic browser clock between visible meter transitions, excluding approach. Placement and autonomous phases are checked separately against 3 s and 15 s (±0.6 s each for HUD tick and polling uncertainty). The test also checks monotone progress, the departure to helm, suit and pressure, and actual repair outcomes. A failure exits nonzero and retains the phase, error and available game screenshots.
