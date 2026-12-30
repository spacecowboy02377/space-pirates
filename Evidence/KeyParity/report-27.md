> Historical findings only. The live trace and table paths below have since been regenerated; use [the current report](report.md) for integration status.

# 27 · Flight command parity

**Not equivalent.** All 45 controls in `Docs/Field-guide.md:18–33` were exercised outside Options; there was no wholly missing key. Seven of 143 paired cases produced different gameplay states. The most consequential: **4 → F** can make the WebGL watch fire instead of changing ammunition. Some other controls fail identically in both clients.

Two independent offline builds produced byte-identical [turn traces](results.json) and [case tables](cases.tsv); see [digests](repeat.json). 1,957 paired turns, **565 of 599 checks passed**, 34 unmet expectations in 30 cases. These are checks, not 34 independent bugs. The serialized worlds and acting hand's axes matched throughout 136 cases; agreement alone does not mean the action was correct. Source references below are to the revision fingerprinted in `results.json` (`hashes`). Only private tests and evidence were added.

## Gameplay differences

### 1. A quick follow-up can send a different command on WebGL

Start at the helm with an enemy selected, press the first key, release after 8 ms, press the next after another 8 ms. The `burst.*` replay withholds the intervening Bridge view, **not** the first command. `fresh.*` delivers it. All nine pairs work with a fresh view; six change the resulting world without it:

| Case | Unity | WebGL before a fresh view |
|---|---|---|
| `burst.4-F` | Gun, missile selected, no shot | Gun, cannon still selected, `volley → focus 34`. By frame 7 an AI shot is in flight and ammo is **69 vs 70**. |
| `burst.5-F` | Lookout marks rival for 14 s | Orders volley; no mark |
| `burst.2-F` | Cabin/refill | Orders volley from cabin |
| `burst.2-E` | Uses grating → Deck | Sends lift (`move.y=1`); stays in Cabin |
| `burst.N-F` | Plots course for ore #2 | Sends volley at ore, refused; no course |
| `burst.O-F` | Docks then casts off | Sends volley while docked, refused; stays docked |

`4 → Space`, `4 → 4`, `N → Enter` still work in the same local batch. This isolates stale interpretation, not dropped packets. `Playtest/src/flight.js:127–130,192–198,219–222` resolves F and E from the last `state.ui`; `Playtest/Host/Bridge.cs:126–130,152,170` can drain multiple inputs before refreshing the view (>25 ms). Unity `Client/Flight.cs:161–165` refreshes the presenter after each press. `Simulation/Guns.cs:63` accepts a captain's focus command even when no longer at the helm; `Simulation/Watch.cs:71–72,129` actually fires.

**Fix:** Send the context intent, not the old action. Resolve secondary and the E-down edge against current room/selection in dispatch order, before the next view goes out. Keep held lift distinct from one-shot use and revalidate seat changes. Don't simply increase the refresh rate. Test the same bursts both ways after the change.

### 2. Equal diagonal aim produces different shots

`aim.diagonal`: hold Up + Right for 1 s, release, Space. Unity clamps to `(0.7071068, 0.7071068)`; WebGL reaches `(1, 1)`. Same target, zone and lance, different velocity: `(196.030, 25.945, -100.912)` vs `(187.690, 39.168, -111.902)`. Each single arrow and Backspace matched. `Client/Flight.cs:236` clamps vector magnitude; `flight.js:120–125` clamps components; `Simulation/Guns.cs:78–79` uses them both. **Fix:** agree on a radial limit, apply it during JS integration and at the shared firing boundary.

## Shared failures and unreachable actions

* **Guests, both clients:** `guest.*-before-ack` vs `*-after-ack`. The host has moved the hand but the guest still sees the previous seat. A captain's `4 → F` orders fire, `4 → Space` tries a refused lance, `4 → 4` repeats slot 1 instead of slot 3, `2 → E` sends lift. An officer's `4 → F` and a deckhand's `5 → F` actually send them **back to the cabin**. All six controls work after acknowledgement. The JS view was delivered throughout these guest cases. `Session/GameSession.cs:53–65` sends snapshots every third tick and returns true for submission, not acceptance. **Fix:** sequence seat changes and dependent actions; resolve in order or defer until the correct seat is acknowledged. Reject a stale or refused transition rather than turning it into a different live action. A browser-only fix will not repair guests.
* **Occupied seats:** `occupied.*` tests both first entry and cycling. `4` retries the human-occupied starboard gun (slot 1 or 3); `5` retries lookout 0 or 1. Repeating never advances. **I → gun:5 / look:2** succeeds without moving the occupant. `Session/Instruments.cs:129–133` recomputes the same slot after `Simulation/Navigation.cs:64–68` refuses it. **Fix:** bounded wrap past occupied human seats on shortcuts, retaining the correct broadside, bot rules and exact I selections. Explain when no slot is available.
* **Misleading cease-fire:** `combat.retarget`: F on #34, T to #35, both strips still read “Hold fire”; F **retargets** to #35. `combat.order-label`: on the original target K says “Order volley” while the strip correctly says “Hold fire” and F stops it. Compare `Client/CanvasHud.cs:134–135`, `hud.js:47`, `Session/Panels.cs:35` with `Simulation/Guns.cs:63`. **Fix:** derive one caption from whether `focus == locked`; label switching targets explicitly, or provide a separate unconditional stop.
* **Unusable pilot controls:** `crew.advertising-*`. Chart and Trade offer course, Trade also offers P to officers/deckhands. Enter and P are both denied, but P replaces the lock with Anchorage (`-1`). `Session/Panels.cs:11,139,146`, `Instruments.cs:99`, `Simulation/Navigation.cs:30,40`. **Fix:** gate pilot controls with the same helm/fleet eligibility as the authority, keep chart selection available, and don't change the lock on denial.
* **Guest Trade panel:** `guest.captain-dock` sails into range, docks successfully but stays on tab 0. G opens Trade; after casting off tab 6 remains open. In `crew.helm-*`, G at sea opens Trade even though the market entry was refused. The player is still in the cabin; no unauthorized purchase was observed. **Fix:** in `Instruments.cs:128,140`, react to confirmed room/dock transitions, not `GameSession.Input` submission success and pre-command `S.docked`.

## Other parity differences

* `restricted.medbay` / `restricted.exiled`: Unity blocks the key path; WebGL still opens K, and Space attempts a denied lance in medbay or opens Crew in exile. `loss.loss` / `loss.air`: early Space sends `!relaunch` on Unity but no gameplay order on WebGL. Neither relaunches early; the enabled rescue button works in both. No authority bypass observed. **Fix:** agree on read-only panel access and countdown feedback; guard gameplay consistently (`Flight.cs:48–50,199–203`, `flight.js:108–109,209–218`). Browser-default button activation is outside this replay.
* `camera.free`: same rightward/downward gesture, initial ship-relative camera Z −2.176 in both, then **−19.053 Unity vs +14.003 WebGL**. Wheel zooms in both, but `camera.chart` leaves Unity at 72 while WebGL zooms to 67.7 over the canvas. **Fix:** reconcile horizontal sign across mirrored X and agree on wheel handling with a panel open (`Client/OrbitalStage.cs` `FrameCamera`, `stage.js` `bind` / `observe`). This is camera behavior, not a world-state difference.

## Coverage that passed

| Inputs | Observed outcomes and witnesses |
|---|---|
| W/S, A/D, Q/E, C; 1–6, I, E | Signed helm change, persistent throttle, release and brake, foot movement, hatch, repair and vendor interaction. `stations.cycle` selects, leaves and remounts all eight guns and four lookouts. |
| T, Z, X, Space, F, arrows, Backspace, L | All four hulls, actual shot kind, section and target, shot refusal on wrong arc, AI volley/stop, cooldown, point defence, spot and interception. `combat.*`, `aim.*`, `lookout.*`. |
| K, R, H, B, J | Stock Raid: choose drive, disable with lance, close with Enter, board with B. Repairs include full placement and autonomous seal, cancelled/restarted drive patch restoring steering. Board/return, selected opponent, blade/sidearm, surrender, accept/bounty, appointment and escort orders. |
| N, M, P, O, G, Tab, Enter, U | Stock Free sail haul including speed check, mining, home, sale; chart selection and toggling; all three stalls, equipment and contract. Crew can mine and fire in authorized seats but cannot steer or cast off. |
| Y, right-drag, wheel, F1, F2, V, Esc | Tracking toggle, orbit and zoom input; panel toggle/repeat, guide/log, HUD hide/restore. V synthetic push/release only online. All **150 Options checks** pass across solo, host and guest officer, including game keys and mouse, neutralization, resume and solo-only simulation freeze. |

## Reproduction and limits

From `D:/space pirates` with the installed .NET 8 SDK, Node and Playtest dependencies:

```text
node Tests/KeyParity/repeat.mjs
node Tests/KeyParity/inspect.mjs --failures
node Tests/KeyParity/inspect.mjs burst.4-F fresh.4-F
```

`repeat.mjs` runs `run.mjs` twice in fresh processes. **Exit 1 is intentional while contracts fail**; inspect verifies counts, controls outside Options, case rows and trace integrity, not that the game passes. `--first` lists the first differing command/state in each applicable case. `results.json` contains ordered keys, time, raw JS packets, `unityDelta` from the previous native state and `webOverrides` relative to the current native state. `!` means an actual `World.Act` rejection. Movement renewal frequency is recorded but not treated as a mismatch by itself.

The harness compiles real Flight, Bridge, session and simulation sources with private Roslyn output and two passive observers (`Instruments.Press` and `World.Act`). It uses HelmPause's level/down edges and RadioWatch's memory-only transport, FlightFocus-style JS events and Parallax-style CPU scene probes. Actual `Flight.Update`, HUD Sail/Tray, JS flight/HUD listeners, `Bridge.Dispatch`/`Frame`, session input and world ticks run on separate paired worlds. Stock Free sail and Raid are supplemented by fixed station, rank, damage and target fixtures. Camera checks use the native input/free-orbit calculation and settled WebGL observer, not rendered frames. No editor, browser, real device, network, server, live save or shared build was used. No claim about OS focus, trusted button activation, GPU rendering, audio transport or the frequency of the reproduced timing windows.