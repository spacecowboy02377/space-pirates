# Current native HUD handoff

**One reproduced feedback defect.** At `fire-limit-denied/0/1260x780/0` the unobstructed, ready starboard gun shows `Fire limit / 166 m`. `Instruments.Press("primary")` fails without consuming a cooldown and `GameSession.Notice` says `Face that gun port toward a visible enemy within 510 m`. The native trace contains both strings in the same repaint. Turning the ship is not the remedy.

- Reproduce with `python -B Tests/NativeLayout/check.py`, then inspect `actual.draws.jsonl.gz`, especially `last-shot`, `fire-limit`, `fire-limit-denied` and `reload` at panel 0. The case seeds 95 inert projectiles, then another gunner fires a real shot into the final slot. Removing just one seeded projectile lets the unchanged primary order fire and enter reload. The layout tests validate actual pressure, shots, cooldown, captions, reticle and control geometry; they do not certify refusal wording.
- `Simulation/Guns.cs` rejects at `World.ShotCap` (96). `Session/Telemetry.cs` reports `Fire limit` but `Session/Explain.cs`, `case "fire"` (line 38 in this snapshot), falls through to range/arc advice. `Client/Flight.cs:SyncNotice` forwards the refusal. Consider checking the projectile cap before generic advice and keeping the existing empty-magazine and cooldown messages. Retest after freeing one slot. No production edits were made.

**Two text-fit risks, not confirmed Player clipping.** `python -B Tests/NativeLayout/typefit.py` measures the Windows fonts named by `CanvasHud.Type` over fully exposed draw calls. `typefit.json` records the trace and font hashes. Both cases recur across all ten viewport sizes; the physical scale changes but the logical space does not.

| First trace ID | Text / face | Advance vs width | Two nominal lines vs height |
|---|---|---:|---:|
| `lookout/0/800x600/0` | `#1   /   Captain   /   Starboard watch` · Consolas 15 | 304 > 280 | 36 > 24 |
| `boarding/0/800x600/0` | `Quartermaster Rook boarded Secondhand Ghost` · Bahnschrift 14 | 311 > 293 | 34 > 28 |

Check the role line and recent event rail in `CanvasHud.Sail`. Reducing separator padding or using a shorter callsign in the event would preserve the current hit rectangles. The smaller end of the original size matrix also reaches 7.62 px requested text and 18.41 px button heights at 800×600. These are geometry/metric observations, not proof of platform glyph coverage.

**Current acceptance:** 206 scenarios, ten sizes, 3,567 repaints including scroll pages, 74,683 centre probes and the same number hidden, 9,040 actionable tray rows. No geometry or routing failures. Deck ink cleared visible controls in 183 tray-open repaints; focus had a caption and eight gold strokes beside the tray in 58. The occupied dial was checked in 60 foreign-cabin frames while the card kept home pressure. At 28 kPa the needle was +55° with alarm; at 28.01 kPa +54.975° without alarm. The two JS witnesses are in `../Parallax/results.json` (`24/enemy-low`, `24/enemy-clear`). All three cold runners use isolated artifacts and no earlier report as input.
