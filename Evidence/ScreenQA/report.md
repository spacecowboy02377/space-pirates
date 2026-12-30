# Stage-H · lookout acceptance

**Mechanics passed twice. Strict HUD review failed on four reproducible display issues.** No browser errors in either focused run. Same candidate throughout: `SolarCutthroats.dll` SHA-256 `98839ef31097c481215ad110d3d0fef292fd20004c9c6c2068b724cf21fc2317`; `Flight/flight.js` SHA-256 `41298de7c7625359dfee184c79535de61c8c29f0451480903b8e7fb2dc2b7604`. Each run used a separate verified copy, two muted Chrome contexts, its own saves and its own dotnet child on 127.0.0.1:39427. All children stopped and temporary copies were removed. No production changes.

| Focused evidence | Result | Cannon while active / after expiry | Last refused / first accepted L |
|---|---|---|---|
| [Normal](2026-12-29T09-33-27-033Z-KbC6jo/screen.json) | 0, mechanics pass | 821 / 4625 ms | 5895 / 6199 ms |
| [Strict](2026-12-29T09-36-51-553Z-QrrlAG/screen.json) | 2, same mechanics pass, HUD findings | 768 / 4573 ms | 5841 / 6137 ms |

Times are browser input offsets, not exact simulation ticks. Each capture contains 17 JPEGs and a paired HUD/input timeline. Reproduce with `node Playtest/qa/screen.mjs --stage-h [--strict]`; see [the QA guide](../../Tests/ScreenQA/README.md) for offline replay and controls.

- **Spot:** K → Take lookout → Intercept / L. Once K offered Mark target F, F logged “Secondhand Ghost marked • lead assist”; Space spent one round and the rival confirmed 91% hull. No exact mark duration or accuracy improvement inferred.
- **Screen:** L spent one charge. Identical cannon setup: one shot deflected at 100% hull, the next hit to 76%. During recharge K replaced the button with a non-clickable countdown, and an early L spent nothing. Clicking the returned button spent one charge and restarted the six-second countdown. A fresh keyboard deployment was confirmed by stock and a new field event.
- **Board:** Rival used Ion drive → lance → B. K changed from Mark to Repel boarder / Sidearm. F then Space produced 240 → 191 → 141 HP on both HUDs. The boarder went to medbay and ship controls returned with 69 rounds and three flares unchanged. Hired hands helped; final blow not attributed to the lookout.

## Minimal HUD reproductions (both focused runs)

1. **Misleading F during join protection:** lock the newly joined ship and immediately take lookout. The [guide says F mark](2026-12-29T09-36-51-553Z-QrrlAG/options-Beacon.jpg), but F [opens Chart](2026-12-29T09-36-51-553Z-QrrlAG/chart-Beacon.jpg) until marking is available.
2. **Stale rejection:** try L just before re-arm, then press it again when charged. [A new field and reduced stock appear alongside the previous rejection](2026-12-29T09-36-51-553Z-QrrlAG/third-Beacon.jpg).
3. **Wrong boarding hint:** stay at lookout and have the rival board. [K and the action bar show Sidearm while the guide still says F mark](2026-12-29T09-36-51-553Z-QrrlAG/board-Beacon.jpg). F actually damages the boarder.
4. **Stale ship sight:** in the same duel compare [before](2026-12-29T09-36-51-553Z-QrrlAG/mark-Beacon.jpg) with [after F](2026-12-29T09-36-51-553Z-QrrlAG/sidearm-Beacon.jpg). The caption remains HULL / 52 M while the boarder is 11 m away. The caption-mask overlap is 1.0 in both runs.

The [initial longer capture](2026-12-29T09-28-04-953Z-JfaL9g/screen.json) reached medbay but the legacy audit failed on its expected “14 s” option. The [eligible K panel](2026-12-29T09-36-51-553Z-QrrlAG/spotReady-Beacon.jpg) instead says Mark target F. This initial capture is not counted as a pass. It also showed [“1 FLARES” after the fifth deployment](2026-12-29T09-28-04-953Z-JfaL9g/repeat-Beacon.jpg); the focused route deliberately does not repeat depletion or resupply.
