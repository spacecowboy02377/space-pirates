# Nameplates — CPU replay

From project root with the installed .NET 8 SDK, Python/Pillow, Windows fonts, Node and existing Playtest dependencies:

```
python -B Tests/Nameplates/check.py
python -B Tests/Nameplates/check.py --trial
python -B Tests/Nameplates/verify.py
```

Run separately. The first command tests **actual** source and exits 1 on ambiguous labels before integration. The second uses the same source plus the **proposed** strings in `wiring.py`, in a disposable directory under `Evidence/Nameplates`. The third checks the recorded commands, selection/key/tone traces and serialized world samples match, and requires a passing trial. `Evidence/Nameplates/integration.diff` is for parent review, NOT applied. Once wired, rerun the first command alone for the current tree. Roslyn uses installed assemblies directly; no editor, sockets, package restore or saves.

## Call sites

- `Solar.Callsigns.Pirate(Hand hand, int cells=18)` returns `P5 Rook` or `B7 Watch 7` for the current public **signed** hand ID. For a marker, pass the displayed hand, never a cached slot. Use 16 cells for both marker and duel, 13 for remote station, 11 for Promote, 18 for plain crew (reserve room for distance/room; see diff). Keep `YOU` and `Free`. Duel follows `Opponent()` / `Readout.foe`; promotion follows `Readout.pick`. In a real replay these differ, e.g. pick P3, active foe P5. The later explicit strike hits P6 alone. The native marker uses `Callsigns.Cells(string label)` instead of `label.Length` in its existing width clamp. Flight builds the same player/bot tag and clipped name from `p.id` and `p.name` locally; the trial checks exact marker text parity, not just different colours.
- `Solar.Callsigns.Vessel(Ship ship, int cells=20)` prefixes the hull ID, not design, grantor, faction or captain. Use default on lock/chart, 13 on order/action labels and 0 for ID alone. Null objects return null to preserve ore/port and empty station fallbacks. Existing own-hull headers already show the number. Keep names and event text in world state untouched. No tokens, server-only fields, lookup cache, extra Readout fields or wire changes.
- Never parse labels as keys. Existing QA matching exact names (`Muster`, `fleet.mjs`, `insurrection.mjs`, `founder.mjs`) may need to match command keys or stable ID prefixes when adopting. This does not fix a stale generic Promote command after the selected hand leaves; the tests click the current live row.

## Scope of the proof

Five live in-process voyages across the four designs. All movement, handoff, boarding, fire, surrender, capture, promotion, escort order/release, disconnect and resume use `GameSession` and actual `Instruments` choices. No manually assigned simulation state. Equal-range, equal-HP namesakes switch focus, go below (no strike through planks), reappear, then transfer as same-rank friendlies. One captain returns with a new display name after capture. A captured hand signs back in alongside a **new** namesake. A held hand temporarily has a negative bot ID, not the original player's positive ID; the UI cannot infer a hidden ticket. IDs are voyage-scoped.

The native probe uses `Tests/NativeLayout` recording surfaces with the current camera, CanvasHud and TacticalDisplay; `scope.mjs` runs real Flight snapshot, vessel pose, camera, scope and HUD methods with empty THREE groups and CPU draw/text sinks. Pillow checks advances at emitted native widths and Flight desktop-grid lock/duel budgets. CJK uses at least one em per glyph. This is not a Unity/GPU/browser screenshot, a glyph-availability guarantee or general collision avoidance for co-located avatars; overlap checks concern the tested separated deck poses only. Evidence JSON contains phase data, projected measurements and comparable traces. `comparison.txt` summarizes the result.
