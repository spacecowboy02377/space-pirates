# Regression evidence — 2026-12-29 (UTC)

**Fast passed. Deep failed.** The shared game and some harnesses were being edited during this session. Each log reports the program actually built then. Later targeted runs do not change earlier exits and cannot be combined into a green full-suite result. [Commands, prerequisites and isolation](../../Tools/Regression/README.md).

| Run | Passed | Failed | Runner exit |
| --- | ---: | ---: | ---: |
| [Fast, from outside the root](fast-20261229T095116Z-_ajynfak/summary.json) | 3 | 0 | 0 |
| [Full deep plus WorldSoak](deep-20261229T094355Z-euq0eej0/summary.json) | 23 | 5 | 1 |
| [Later bridge, navigation, geometry and claim checks](deep-20261229T095036Z-c358v717/summary.json) | 6 | 2 | 1 |
| [Later prize, trade and open-world checks](deep-20261229T094947Z-nqyvs8av/summary.json) | 2 | 1 | 1 |

The last fast run took 8.37 seconds. The extended deep run took 294.23 seconds and included [108,000 endurance ticks](deep-20261229T094355Z-euq0eej0/Trials.log), the [full mesh sweep](deep-20261229T094355Z-euq0eej0/Reach.log) and [single-CPU WorldSoak](deep-20261229T094355Z-euq0eej0/WorldSoak.log). Runner self-tests: `python -B -m unittest discover -s Tests/Regression -v` — 6 passed, including intentional child failures and timeout handling.

## Outstanding failures in the focused reruns

- [RoutePlan](deep-20261229T095036Z-c358v717/RoutePlan.log) exited 1. Two checks failed: “Mine now” did not correspond to a valid order, and a depleted target/stale course remained on the chart.
- [ClaimRace](deep-20261229T095036Z-c358v717/ClaimRace.log) exited 1. Three checks failed around Enter on a spent lock: misleading feedback, overriding the depletion stop and consuming a stale order without a visible course action.
- [OpenWorld](deep-20261229T094947Z-nqyvs8av/OpenWorld.log) completed 23 checks and exited 1. Two failed: restoring a visible opponent after a human departure and avoiding a blocked prize contract when no rivals are available. [PrizeAudit](deep-20261229T094947Z-nqyvs8av/PrizeAudit.log) passed 43 cases and [TradeAudit](deep-20261229T094947Z-nqyvs8av/TradeAudit.log) passed 34.

## Differences across revisions

[BridgeDeck](deep-20261229T094355Z-euq0eej0/BridgeDeck.log) and [RouteAdvice](deep-20261229T094355Z-euq0eej0/RouteAdvice.log) were red during the full run (shop actionability and a missing wrong-ore hint). Both passed in the later focused run, alongside NativeLedger, PilotBook, BowClearance and Geometry. The [original extended OpenWorld run](deep-20261229T094355Z-euq0eej0/OpenWorld.log) aborted in `fleet` at frame 112780 on a denied course during relaunch cooldown, exit 2. Independent diagnostics still covered the remaining scenarios and exposed the two failures above. The subsequent full OpenWorld invocation reached `END`, **not** a passing result.

Earlier development runs retained for comparison: [initial fast](fast-20261229T093649Z-rbb0qwdu/summary.json), [initial deep before the plan expanded](deep-20261229T093713Z-htru5sfm/summary.json), [bridge/navigation subset](deep-20261229T094856Z-kpmg_3zp/summary.json), [repeat fast](fast-20261229T094938Z-90ehv2b9/summary.json). These are offline tests of shared rules and data, not Unity, browser, network or release validation.
