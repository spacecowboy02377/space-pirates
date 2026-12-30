# Keel crawlway — Stage J browser acceptance: PASS

Two consecutive runs of `node Playtest/qa/bilge.mjs` from `D:/space pirates`, each in a fresh sandbox. Both completed all checks, with no browser errors. Each row links to its HUD observations and a comparison of the original screenshots. Timings are observed placement + hands-free seconds (targets 3 + 15, ±0.6 s for each phase).

| Evidence | Stock EVA | Crawlway seal | Outer skin EVA | Return to Anchorage |
|---|---:|---:|---:|---:|
| [run-FKOvkq](run-FKOvkq/bilge.json) · [frames](run-FKOvkq/comparison.png) | 2.962 + 14.969 | 3.004 + 14.983 | 3.014 + 14.967 | 155 → 90 m |
| [run-NRnd2F](run-NRnd2F/bilge.json) · [frames](run-NRnd2F/comparison.png) | 2.953 + 15.067 | 2.973 + 15.037 | 3.020 + 14.967 | 154 → 89 m |

- **Before:** Keelwing's Starboard 1 solar laser, no trim, hit a stationary Secondhand Ghost twice (once per fit). Both HUDs confirmed each single shot as a keel breach, 100% → 83% structure. With manual watch and no crawlway, R from below routed to Keel EVA: 26.5 s suit at robot handoff.
- **After:** At the shipwright, 250 → 95 cr for level 1. The same R command placed the tool below without spending suit air (30.0 s). The captain left for the helm while the robot worked. The leak sealed but structure stayed at 83%; the remaining outer skin still needed Keel EVA to restore 100%.
- **Persistence:** The same ship returned from outside docking range. The shipwright still showed level 1 fitted, no purchase button and 95 cr. Separately, a solo purchase, redock, exit and new solo browser context restored the fit and 95 cr. Private sessions are not used as a solo save.
- **Minor display discrepancy:** In both `10-exterior-still-required.png` captures after sealing, triage reports 83% reserve while the air gauge shows 84%. This did not block repair or progression.

[Controls, rerun instructions and methodology](../../Tests/Bilge/README.md). The earlier `run-7sCPfs` passed the repair and save path before the out-of-range return leg was added; it is not counted above.
