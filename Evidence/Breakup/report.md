# Stage-P • Breakup 94 — 501 offline Flight draws

[Comparison](comparison.png) · [Commands](../../Tests/Breakup/README.md) · [Audit](audit.tap) · [Strict](strict.tap) · [Positions](samples.json) · [Surface distances](contacts.json) · [Cold return](reentry.json)

**11 passed; four proposed presentation gates failed.** Disabled Ghost #1, 14 HP, three hull leaks, active sail repair, boarder on deck. Storm lance at tick 300 split the rig. Air exhaustion at 1406 left all seven sections together, no blast. Repro: `python -B Tests/Breakup/run.py --audit --strict`.

|Observation|Isolated recommendation (not applied)|
|---|---|
|`coast`, tick 261, 35.844 m/s. After 1 s the first eight painted plates advanced 35.961 m along travel, Hull pivot 0.579 m, submitted Hull_iron vertex 0.501 m. [Frame](frames/coast-home-age30.png).|`ships.js` Vessel.frame: apply Wreckage's last live velocity and time origin to the seven split visuals only, not simulation/navigation, across swaps.|
|[Split](frames/hit-home-lost.png) and [air](frames/air-home-lost.png) instantly restored a 1.916 m radius tear. Restoring only that uniform changed [1,143](frames/hit-home-lost-cut-control.png) / [1,141](frames/air-home-lost-cut-control.png) pixels; restoration residual zero.|`Prize.OnLoss` rightly clears live holes. Preserve last witnessed cosmetic cuts by vessel ID and reproject on rig changes; clear at replacement/reset.|
|Observer Y followed automatic lock #1→#38, turned 146.12° / 146.16° by +0.3 s, lost sight on the loss frame. Free orbit 0°, gun focus zero. [Before](frames/hit-tracked-approach18.png) · [loss](frames/hit-tracked-lost.png) · [after](frames/hit-tracked-age9.png).|Decouple target camera from Instruments.Select fallback. Hold the existing view on target retirement until an explicit new selection.|
|All four disabled full↔LOD changes put the working marker 0.205 m off its cut until next packet. Minor registration error, not evidence of a conspicuous floating scar.|`Debris.sync` reads the old anchor before `Vessel.frame`. Reposition active exterior tools after the new mesh updates damage, without repeating events.|

30 submitted hull-mark centres ≤0.105 m from skin; no surviving scar, stale wake, orphaned crew, repeated blast or ghost hull. 21 detail swaps. First sight +5.1 s matched continuous section vertices. Relaunch #69/#65 and their next kills isolated correctly; 30 s expiry hid the original wreck. Captured Ghost casualty only, not native Unity.