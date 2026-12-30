# Contested mining: stop on payout

`World.Step` moves ships before it settles extraction. A payout snapshot could show a recharging deposit with a powered course still pointing at it. Enter disengaged the pilot before the next tick could brake. `Exchange.cs:135–137` now retires the destination at settlement; `Navigation.cs:95–100` zeros throttle only for matching approaches and clears matching standing orders. No change to velocity, an ordinary helm handoff, live claims, cancellations or selection.

- [Before](baseline-race.txt): ClaimRace had 3 remaining failures, not the historical 10. Enter at f1083 left 45.1 m/s after 3 s. [After](verified/ClaimRace.log): Enter at f1083–1086 always gave the recharge hint, zero throttle and 0.0 m/s after 3 s. Normal disengagement retained 0.73 throttle. Release, shipmate sharing and natural reacquisition passed.
- [New red](red/ClaimFix.log) → [green](verified/ClaimFix.log): at f300 the winner, runner-up and ordered escort had 0.95/0.97/1.00 thrust before, all zero after; the alternate route stayed at 1.00. A last-tick voluntary stop still lets the runner-up finish its approach and start from zero.
- [TradeAudit](verified/TradeAudit.log) 32/32 non-persistence cases, including 64 races and 32 escort rendezvous; [BowClearance](verified/BowClearance.log) 1,152/1,152 cuts; [NavFix](verified/NavFix.log) 84/84; [WorldSoak](soak/WorldSoak.log) 2,793,748 ticks. Simulation, MarketFix, PilotBook, FirstWatch, RouteAdvice, ShopActions, Receipts, BridgeDeck, Session and Trials also passed. Offline .NET 8, private temporary `bin`/`obj`/CLI directories, no save or transport tests.

## Parent handoff (not edited)

- **ClaimRace 190/191 checks.** `StaleLock`: client f480 has not seen the f481 payout. `Session/Explain.cs:18` should handle `case "course" when World.Helm(h,s) && state.nodes.Exists(n=>n.id==o.n && n.cool>0): return "Deposit recharging • N for fresh ore";` before the shared course/brake fallback. Preserve the prior flagship guard. `Instruments.cs:100–103` already warns on all observed post-payout frames. An unconditional `if(Spent())` before the toggle would guard inconsistent older snapshots, but no presenter change is required for the current payout. `Panels.cs:9–16,137–143` already hides spent course/start actions and retains Stop mining.
- **[RoutePlan recheck](recheck/RoutePlan.log) passed all 62 checks.** The [prior failure](verified/RoutePlan.log) expected a spent lock after N correctly switched to live #33. A separate concurrent update now explicitly reselects #2 before inspecting its depletion. The earlier `Retarget` failure also cleared after the separate lock-aware Telemetry update. No existing tests or Session files were edited here.

Re-run a case from the project root (replace `ClaimFix` with `ClaimRace` for the full original reproduction):

```sh
python -B -c "import runpy; from pathlib import Path; run=runpy.run_path('Tools/Regression/run.py')['run_case']; out=Path('Evidence/ClaimFix/recheck').resolve(); out.mkdir(parents=True,exist_ok=True); raise SystemExit(run('ClaimFix',out,150)['status']!='PASS')"
```
