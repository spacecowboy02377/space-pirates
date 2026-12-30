# Native HUD: role and event text fit

**Reproduced two wrap risks in current and the archived 04, 04.1, 04.2 and 04.3 sources.** On every version, 258 risky text draws became zero across ten viewports. This is an offline managed `CanvasHud.Paint` replay and Windows/Pillow 13.0.0 font measurement, **not** a Unity screenshot or proof of Player clipping. No production file or release was patched.

[Two-hunk patch](../../Tests/FitSignal/CanvasHud.patch) · [Rendered comparison](Measured/Plates.png) · [Measurements](Measured/layout.json) · [All run totals](Measured/summary.json) · [Negative control](Narrow/negative.json)

| Current stock witness | Draws | Before: advance/width, pitch used/height | After | Modeled ink outside |
|---|---:|---|---|---:|
| `lookout/0/800x600/0` · `#1   /   Captain   /   Starboard watch` | 123 | Consolas 15: 304/280, 36/24 | Bahnschrift 15: 234/280, 18/24 | 128 → 0 px |
| `boarding/0/800x600/0` · `Quartermaster Rook boarded Secondhand Ghost` | 135 | Bahnschrift 14: 311/293, 34/28 | Consolas 12: 301/303, 14/28 | 2 → 0 px |

`CanvasHud.Sail` only. Keep the full ID, rank, station, separators, crew name, hull and event order. Keep the 280×24 role label; choose the existing proportional face above 31 characters and 12 instead of 15 only above 40. Long signals (`Callsigns.Cells` > 33) use the full existing 303×28 plate, centered in mono 12. Short signals keep the old inset and size. No new type system, changes to the event cache, larger plates, extra rows or input changes. GNU `patch -p1 --fuzz=0` succeeded in private copies on all five inputs. Exact patch SHA-256: `53b6840e74b195a8016400407d79a0dab982d45ae5dba4406076580944d6a794`.

## Controls and coverage

- Stock `Tests/NativeLayout/check.py` + `typefit.py` on fresh trees, before and after. **Current:** 206 scenarios, 9 panels, 3,600 repaints, 179,624 exposed text draws, 75,345 visible and 75,345 hidden centre probes, 9,040 tray rows, 2,413,974 checks. Zero failures. Every non-target operation, button, key, caption, tint, plate, probe result and per-view minimum matched. Deck beside tray: 181; focus beside tray: 58; foreign cabin: 60. The corrected `Fire limit • wait for a shot to clear` appeared in all ten denied-shot views.
- **Per side across the five stock runs:** 17,872 repaints, 892,376 text draws, 374,293 visible and as many hidden probes, 11,983,119 checks. 1,290 risky draws → 0. Current and 04.3 both passed 16/16 stale cancellations and 16/16 fresh lance presses. The earlier releases lack bound primary keys and used their SHA-checked release-era Audit/Scenarios pair; no held-trigger claim for them. See `Pairs/<version>/inputs.json` and each `actual.json`, `actual.draws.jsonl.gz`, `run.txt`, `typefit.json`.
- **Separate matrix per version:** 594 rank/room/post and ID combinations through `int.MaxValue`; 141 name cases × four hulls, 564 real boardings, 12 surrender/accept receipts, all four cached rail positions. Controlled role states are presentation probes, not permission tests. 12,060 repaints, 206,186 visible and as many hidden probes, 30,660 target draws, 1,173 distinct samples. **528 distinct risks (391 roles, 133 boarding notices, four receipts) → 0.** Forced Windows fallback tests on current only: Segoe UI/Courier New 667 → 0; Arial/Courier New 723 → 0.
- The original fit rule is unchanged. A second check measures bounded per-word wrapping, including a one-em minimum for CJK, and rasterizes each distinct target before cropping to its measured rectangle. All stock target labels were single-line after; 23 matrix samples used two lines. Zero patched target masks extended outside. The sheet magnifies actual measured masks 2×, with escaped ink in red. It does not assert installed glyph coverage. Longest ordinary notice has **2 logical pixels** spare, and two lines can use **28/28**. Unity fallback, kerning, line spacing and scaling remain unverified; at 800×600 the existing minimum requested size is 7.62 physical px.
- **Negative control:** Keeping the fixed role but trimming long notices to proportional 13 in their old 293-wide inset passes the stock examples yet fails 54 distinct matrix samples. `board/24/451/0/800x600` (18 W characters) measures 358/293, 32/28 on that variant across ten sizes, versus 301/303, 14/28 on the patch.
- **Beyond the replay:** [`Limits.json`](Limits.json) bounds mixed ASCII names and decimal IDs under the additive Windows metrics, checking non-positive pair expansion, 540 role/ID-length classes and 756 name-length/cell-cost/hull classes per font combination. The widest short boarding notice in the Arial fallback measured 283/293. A rare eight-digit role, `#44444444   /   Deckhand   /   Bow watch`, reached exactly 280/280 with no modeled ink loss. These are conservative generated bounds from the captured styles, not additional managed trace IDs or a guarantee about Unicode.
- **Current source recheck:** After concurrent `GameSession.cs`, `Explain.cs` and `Exchange.cs` changes, fresh [current A/B](Live/current/inputs.json) and [negative](LiveTrim/negative.json) runs reproduced the earlier compressed traces byte for byte. [Latest measurements](LastCheck/summary.json) and [plate](LastCheck/Plates.png) match the current entry above. These repeats are not double-counted.
- `Tests/ImpactRead/Native.cs:72` is a separate historical stub that filters log labels by `x==32`; it would miss long notices drawn at x=22. It was not changed or used as the acceptance recorder.

## Rerun from `D:/space pirates`

Use new alphanumeric labels each time. The first command applies the patch **only to private copies**. The second streams the paired traces and enforces source, interaction, formula and mask checks; the third renders the data. Requires the existing local .NET 8 SDK, patch, Python/Pillow and Windows fonts.

```sh
python -B Tests/FitSignal/check.py Replay --version all
python -B Tests/FitSignal/verify.py Replay Review
python -B Tests/FitSignal/render.py Review Plates
python -B Tests/FitSignal/limits.py Review Bounds
python -B Tests/FitSignal/negative.py Mutant
```

After integrating, use `python -B Tests/FitSignal/check.py Integrated --as-is` on current instead of applying the patch twice. To recheck the supplied recordings without recompiling: `python -B Tests/FitSignal/verify.py Pairs Recheck`.
