# Parallax — tactical HUD audit

**Current source:** `results.json` passes 2,558 checks over 86 samples, including 120 camera turns, 72 drag steps and 30 retarget steps. The occupied cabin dial follows hull 34 at 28 and 28.01 kPa (alarm on then off), while the card stays on home hull 1 at 100 kPa and the chart tracks hull 35. `P501 Defender` is bracketed on the weather deck, not through the cabin ceiling. DOM masks are controlled inputs, not browser measurements. See [the native handoff](../NativeLayout/Findings.md).

## Historical pre-integration A/B

The numbers and fix sites below are archival. The old `candidate.json` is not paired with today's `results.json`.

Source replay: **120 failed checks out of 2,180** across 84 simulation samples. The isolated candidate passed **2,180/2,180** with the same 48 groups and nine recorded source hashes. No runtime change applied. Versions, reproduction and limits: `Tests/Parallax/README.md`. Exact trial edits: `Tests/Parallax/candidate.mjs`.

## Fix sites

1. **Screen marker uses hull bearing instead of camera direction.** In `Playtest/src/stage.js:196`, a 90° orbit around a standard neutral start puts iron at camera X −130.938, depth +113.243, NDC X −1.364, yet the arrow points right. A controlled rival at (+125,+19,+180) likewise gives NDC X −1.078 with a right arrow. Wrong side: 45/90 decisive settled arrows, 25/52 during drag, 4/13 during tracked target switches. Keep hull bearing for the lock text and radar. For the arrow, use `const angle=goal.clone().applyMatrix4(c.matrixWorldInverse).x>=0?1:-1;`. In `Unity/Assets/Scripts/Client/CanvasHud.cs:155`, behind-camera markers likewise choose the ship's side, not the lens's. In a controlled stern-looking projection, 27 behind-camera cases failed. For `loc.z<0`, use `sx=loc.x>.5f?45:w-45;` because perspective inverts X behind the lens. Do not flip positive-depth projected markers.
2. **Distant pins fold back to the centre on both clients.** `Playtest/src/hud.js:83` and `Unity/Assets/Scripts/Client/TacticalDisplay.cs:37` clamp only the tangent length. At frame 2171, Anchorage is 2,562.005 m away, but its Flight/native radii are 0.012/0.011; the selected ore at 2,415.309 m plots at 21.879/20.914. At frame 2351 a rival at 2,499.644 m plots at 5.779/5.524. For retained contacts beyond 600 m, normalize `(starboard, −bow)` to radius 74; for tangent length below 0.01 m use `(0,−74)` as a deterministic bow fallback. Preserve local scaling for nearby pins and directly overhead objects. The candidate plots all three distant witnesses at 74 in both clients. No change to simulation, range, bearing or target choice.
3. **Flight search radius contradicts its caption and native HUD.** In `Playtest/src/hud.js:82`, change `dist>710` to `dist>600`, retaining the `locked` and Anchorage exceptions. Actual unlocked rival and iron contacts at 601, 650 and 709 m appeared on Flight but not native. The 599, 600, 711 m controls and out-of-range selected contacts behaved as expected.

## Correct behavior to retain

- All 83 chart snapshots agreed on sorted eligible rows, labels, distances, highlighted target and course action. All four starts used the correct gun side. Camera turns did not change the bow-up radar. A real starboard helm turn moved a fixed rival from +25.974° to −22.307° and back after opposite input. Wind, radial altitude and left/right signs agreed with the hull axes.
- The rival dropped out of sight on frame 1106 and reappeared on 3636. The gun and lookout parked with “Beyond the horizon”; the neutral lookout correctly indicated no hostile lock. Navigation information persisted.
- Boarding an oppositely headed ship changed the camera holder from 1 to 34, not the tactical origin. The chart initially closed, the crew opponent remained 501 while cycling to another ship and going below, and the 197 m chart selection persisted when returning to the helm. No stale duel on return.

Scope: actual shared simulation and Flight HUD source; unmodified native radar/tag bodies with a controlled viewport and drawing recorder. Not an editor, browser framebuffer, packaged build or gameplay-frequency measurement.
