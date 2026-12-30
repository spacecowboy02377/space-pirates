# VolleyIntent — flagship F, offline managed replay

**32/84 baseline cases passed; 84/84 passed in the private comparison.** These are scenarios repeated across four hulls, not 52 distinct bugs. All 32 passing controls retained identical launch traces. The comparison also passed 128/128 existing WatchFix focus guards. Two independent runs per version matched byte for byte.

## What actually fired

- **Lost lock:** `lost-before-key`, `lost-before-resolve`, `wreck`. The player saw Hold fire on #34. Docking or destruction moved the lock to #35. F ordered fire on #35 instead of stopping. In the Keelwing replay the crew fired at frame 30 after docking, or 18 after the wreck. Auto-selection alone did not fire. `Session/Instruments.cs:82–83,124,242` resolves a shared action against the current lock; `Simulation/Guns.cs:69–74` toggles it.
- **Repeated Hold:** `cached-hold`, `two-advertised-holds`, `guest-old-hold`. A cached Hold or two Holds before the next snapshot could restart fire or replace a newer order. An ordinary quick F,F from idle correctly cancelled. `horizon-hold` advertised a Hold rejected by the sight check. `disabled` offered fire on a drifting vessel, but the watch discarded it without a shot.
- **Capture:** `break-before-watch`. Accepting the prize and appointing its former captain, who deserted before the next watch, let the flagship resume its prior order without F. Keelwing fired at frames 54, 78 and 102 against the now-hostile deserter. Waiting one watch prevented this. `Simulation/Prize.cs:186` resets the prize's focus, not incoming orders.
- **Already airborne:** `capture`, `bounty`, `reciprocal`, `wreck-in-flight`. A legitimate missile launched at frame 30 kept steering after capture at 34. At 42 its velocity matched homing, differing from wind-only by 0.881 m/s in the Keelwing example. The reverse ownership change and wrecks showed the same guidance defect. `Simulation/Guns.cs:228` checks existence, whereas collision filtering at :231 skips allies. **No new friendly launches or friendly damage were observed.**

## What should stay unchanged

`moving-zone`: Z previews Stern while the current order still aims at Hull. F on the same ship holds; the next F orders Stern, consistent with `Docs/Field-guide.md:14` and `Docs/Stations.html:302`. Leaving firing range pauses the crew until return. Clearing a course does not clear fire. Hold stops future launches, not rounds in flight. Switching targets does not redirect missiles already tracking a hostile.

## Comparison only

`Tests/VolleyIntent/proposal.patch` requires confirmation after automatic replacement, sends a repeat-safe, target-bound `cease` before sight validation, rejects obsolete Holds against a newer target, and stops offering new focus on non-sailing vessels. It clears newly allied orders at transfer and limits missile steering to current enemies, preserving ordinary flight, wind and collision. The new verb requires a matching host but no extra command fields. No AI priority or recharge changes.

Run `bash Tests/VolleyIntent/run.sh` from the project root. Compare `base.jsonl` and `proposal.jsonl` by case and hull. The fixture uses the shared readout, Gunnery row, actual key dispatch, in-memory guest snapshots and real crew launches, not rendered client timing. Only disposable copies were patched. See `summary.txt` and `inputs.sha256`.
