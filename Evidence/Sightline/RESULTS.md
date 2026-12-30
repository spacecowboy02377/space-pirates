# Sightline · clear-line-of-sight replay

**Current source:** `actual.json` passed 62,549 checks on 2,976 paired frames, repeated byte-for-byte twice. The 976 accepted and 372 refused orders match the historical preview's fire-order/bolt hash; the full source and stimulus are different, not a new A/B. Maximum section error was 0.0001 m in Flight and 0.0002 m in native; neither lost any of 172 settled focus targets per client. Additional checks distinguish the printed range from a refusal threshold, require exactly one current station caption, and reject stale markers on edge cues. Embedded Parallax, NativeLayout, GunDirector, DeckChecks.Sights and ArcSafety passed. [Open issue: refused-fire toast and two text-fit risks](../NativeLayout/Findings.md).

## Historical pre-integration A/B

The descriptions and counts below refer to the archived comparison, **not** today's `actual.json`. The old proposals were not applied or run for current acceptance.

**Result: the production HUD sometimes promises a shot that the simulation refuses.** `actual.json` and `preview.json` compare the same 2,976 paired JS/C# frames (744 each for Keelwing, Silk Knife, Shearwater and Secondhand Ghost). Both replays repeated byte-for-byte in each mode. The private proposal removed all 4,376 failing assertions across 27 client-qualified checks; these are repeated samples, not 4,376 unique bugs. Visibility changes which assertions apply (57,657 before, 57,581 after). The 976 accepted orders, 372 refused orders and serialized bolt results were identical.

| Observation | Flight JS / native C# before | Private preview JS / C# |
|---|---:|---:|
| Refused orders with live crosshair and no warning at the sight | 168 / 168 | 0 / 0 |
| Reticle on invisible lock | 36 / 16 | 0 / 0 |
| Settled focus outside screen, of 172 samples each | 32 / 12 | 0 / 0 |
| Settled focus outside usable tag area | 36 / 40 | 0 / 0 |
| Wrong vertical cue direction | 232 / 53 | 0 / 0 |
| Vertical contact assigned an azimuth | 152 / 152 | 0 / 0 |
| Rangefinder differs from the fire gate's distance | 831 / 827 | 0 / 0 |
| Peak moving-section registration error | 0.8664 / 0.6105 m | 0.0001 / 0.0002 m |

- **No general left/right arrow inversion.** Before perspective division, rear contacts produced 275 left / 315 right cues in Flight and 278 left / 319 right in native, with no wrong-side failure. Do not negate the rear X axis. Vertical direction is the problem. A previous drag-input inversion (`drag-before.json`) was fixed independently in the working source; both clients now turn +22.88° for the +88 px test across the wrap. The proposal contains no drag change.
- **Bearing:** directly overhead was reported as `Starboard 0°`, dead astern as `Starboard 180°`. Four inclined cases disagreed at the integer-degree boundary (63° vs 64°). The proposal quantizes once in the presenter and explicitly names the axes.
- **Fire cues:** `2:range/muzzle-510.2:0:0/0/72` was refused with a live sight showing 515 m (hull centres), even though separate advice already said out of range. The proposed sight uses the selected section and muzzle, shows `>510 m` near the cutoff and removes the cross. The lookout gate instead uses strict centre distance `<110 m`. A legal countertrim was described as blocked in 28 cases; the proposal qualifies the zero-trim advice. A permitted shot is not a guaranteed hit.
- **Regression checks:** ArcSafety, GunDirector, DeckChecks.Sights, Parallax (84 frames) and NativeLayout (3,500 repaints / 75,696 click centres) passed in both modes. `--compare` and `git apply --check --whitespace=error` passed at the recorded source fingerprint. No production or shared test edits were applied.

See `../../Tests/Sightline/README.md` for repeatable commands, CPU engine-boundary substitutions and the separate production and recorder diffs. This run does not attest to rendering, font coverage or Earth-horizon behavior.
