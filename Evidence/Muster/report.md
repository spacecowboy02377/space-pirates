# Muster 32 — prize assignment can silently switch officers

**Reproduce:** From the game root in Git Bash, `bash Tests/Muster/run.sh`. `build.txt` records the isolated .NET 8 Release build (0 warnings/errors); `results.txt` is the original run. Two more executions of this binary produced identical lines. The test exits 1 on six unmet UI expectations, not a build failure. Real `GameSession` hello/orders/snapshots were delivered in memory. All changes to the match used gameplay commands and ordinary join/leave/resume. No sockets, saves, Unity or rendered font/layout tests.

## Wrong officer (fix first)

1. In Free sail, a second captain launches a four-hand ship; two friends using the default `Rook` join that ship as officers #3 and #4. Target the host's drive, fire, board, have the host surrender and accept the crew. J defaults to #3. Choose `pick:4` instead. The highlight moves, but both selections show `Promote Rook | Give prize` with key `appoint` (`results.txt:29–31`).
2. Disconnect #4. Click the already displayed promotion after the next snapshot. The captain last selected #4 at frame 21. At frame 24 the command sent **m=3**, and #3 took the prize without warning. This also happened after a redraw, with different names, after #4 resumed, and on a hosting captain with no snapshot delay (`results.txt:32–40`).
3. Control: click before the next snapshot, or send the same ordinary `appoint` order pinned to the displayed recipient #4 after the snapshot. Both sent **m=4**. The host declined and left the prize unassigned (`results.txt:28,36`).

**Cause:** `Session/Panels.cs` gives the button no recipient. `Instruments.Press()` calls `Select()` before dispatch; when the selected hand vanishes, `Select()` silently takes the first eligible officer. `Press("appoint")` submits that replacement. `Simulation/Prize.cs` correctly resolves `Player(o.m)`.

**Narrow change:** Bind the button to the displayed recipient (e.g. `appoint:<pick>`) and guard against a changed prize or invalid selection. Keep the initial officer default, but on loss of an explicit pick require a fresh choice rather than substituting the next hand. Use the existing order fields; no protocol or simulation change. Add the same short, visible player ID before the name in `CrewEntry`, `StationItem` and `Promote` so full-length names stay identifiable. Do not change stored names or sort by name.

## Names and order

- All 18 legal lengths, including mixed scripts, digits, spaces, hyphens and underscores, survived the snapshots. With a stable roster the selected player became captain in 18/18 duplicate-name cases. A pair differing only at character 18 stayed distinct. A host captain also correctly picked the second officer when `Rook` and ` Rook ` cleaned to the same name (`results.txt:2–24`).
- In all 18 cases the unselected J rows had identical text, subtext and tone. Both eligible labels matched and the Promote text never changed. Even at opposite guns, the captain's I panel showed the same occupant name twice; each gunner saw `YOU` only at their own station (`results.txt:20,25–26`).
- No peer order mismatch. Ordinary J follows roster insertion order; replacing bots can put a deckhand before new officers. The prize list ranks officers first and preserves ties. With one human and one remaining AI officer, the earlier AI was the default (`results.txt:40–41`). That tie policy does not explain the stable-name ambiguity or require a re-sort to fix the unintended transfer.
