# 35 · Solo career replay (Flight Test, Stage-K)

From `D:/space pirates`, using Python with the existing `websockets` 15 package:

```text
python -B -X utf8 Tests/Career/replay.py my-run
python -B -X utf8 Tests/Career/verify.py my-run
python -B -X utf8 Tests/Career/factor.py my-factor-check
```

Use a new name on every live run; never run the two live tests concurrently. `verify.py` is read-only/offline. The last command is a separate defect test, **expected red on Stage-K**: with no rival, the sole human captain should be able to replace an unearned prize contract with an ore job at the factor. Its exit status is intentionally independent from the main career result. The check requires that a replacement not pay for an uncompleted prize.

`bridge.py` owns only the processes it spawns. It refuses a busy `127.0.0.1:39465`, waits for its child's startup banner, checks the served site bytes against Stage-K, then uses `/flight` with the local Origin and no proxy. Saves always go to a new `Evidence/Career/<name>/saves` directory via `--saves`. No save injection, `fresh`, direct simulation calls, port override, time scaling, renderer, private sessions or Unity. The only outbound game messages are `start` in solo, `move` (WASD holds and releases), `press` (keyboard or available HUD choice) and `stop` with a menu acknowledgement. No DOM or GPU result is implied.

## Reproduce as a player

1. Select Silk Knife (05), 4 hands, Free sail. Dock **O**, enter **G**, walk forward to the armourer, left to the shipwright, right to the factor. Buy as below. Sign one job before each departure.
2. Cast off **O**. Open Chart **Tab**, choose the nearest available matching 10 s iron or 20 s gold, **Enter**. Check Trade **U**, wait for pilot braking and `Mine deposit`, **M**. Once the cutter fills, confirm `dock to collect`; **P** home, **O** inside 99 m. Each ore trip starts from the previous dock — no restart to refresh a seam.
3. After the last gold, take the prize job at the factor. Leave and restart the executable on 05; the replay first checks Free sail again, then chooses **Raid**. **K → Ion drive**, fire a single **Space** lance. **Enter** on Disabled, **B** inside 64 m. Fire **F** at the captain, **Space** at cutlass range. Review terms, accept the crew, appoint an officer. **P**, wait out the lock, **O**. Complete the final refit.
4. Restart the executable, reopen 05, dock and walk both stalls to check all seven `Fitted` rows, no duplicate bonus, and an open factor. A stock 24 control was docked before playing; the same callsign returns to 24 afterwards. Both control save files are compared byte-for-byte including modification times.

| Port visit | Fit before next departure | Next job |
|---|---|---|
| Initial | Pressure suit I, foil weave I | Iron |
| 1 | Foil weave II–III | Gold |
| 2 | Officer sidearm I–III | Iron |
| 3 | Keel crawlway, hull plating I | Gold |
| 4 | Arc cutlass I–III | Iron |
| 5 | Pressure suit II–III, hull plating II | Gold |
| 6 | Coil upgrade I–II | Take a prize |
| 7 | Hull plating III, coil upgrade III | Check reload |

## Evidence

`trace.jsonl` includes every input plus selected authoritative HUD frames, wallet and port ledger checks. `summary.json` reports the economy, cost breakdown and times. Each leg runs from the cast-off decision (Raid: first helm frame) through payment at 30 ticks/s, including the post-boarding combat lock. Elapsed-to-max uses a monotonic wall clock from launching 05 through the last purchase, including market walks, the intervening restart and mode change, not the control setup or final verification. This is a practiced input route, not a novice or graphics benchmark. `verify.py` reconstructs the balance and level changes from the trace, checks the save files and audits the reload sequence. All gameplay evidence is scoped to the recorded executable and DLL hashes, not later project source.
