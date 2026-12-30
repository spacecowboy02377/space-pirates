# Crest safety after the refit

**Strict result: FAIL — 43 distinct non-grid shot cases, six failing ship/check subtests, no harness errors.** The 42 outgoing cases include all 30 outgoing centreline crossings. The only other strict case is an incoming Ghost shot. These are measured presentation-clearance failures, not extra gameplay collisions. The simulation ignores the shooter's ship and tests the rival's hull, drives and curtains, not the decorative meshes. All 43 shots continued to a recorded rival wound.

- [tests.txt](tests.txt): `python -B -m unittest discover -s Tests/CrestSafety -v` ran 18 methods: 14 passed, four failed across six subtests. Node 20 printed its JSON-module experimental warning. Exit 1.
- [results.json](results.json): `python -B Tests/CrestSafety/audit.py` exited 1 on the same findings. Includes source and bake SHA-256s, mounting seats, actual finite segments, shot and wound locations, panel checks, diagnostic ordering and Salvos contacts.
- [cases.csv](cases.csv): 125 indexed witnesses. Filter `strict_findings` nonempty for the 43 strict cases. The other rows are 39 additional incoming width-only cases and 43 deliberate grid crossings. `results_path` uses zero-based indices. Optical cards alone do not create rows.
- [Reproduction, scope and definitions](../../Tests/CrestSafety/README.md). The [pre-refit evidence](../CrestSafety/report.md) was not refreshed. The source and paired bake hashes changed on 02, 05 and 10; 24 is byte-identical to that control.

## Original strict gates

| Hull | Shots / wounds | Outgoing lookout / lance lines | Swept or launch contacts (launch subset) | Ordinary incoming line first | Strict cases |
|---|---:|---:|---:|---:|---:|
| 02 Keelwing | 1,712 / 1,544 | 2 / 0 | 2 (0) | 0 | 2 |
| 05 Silk Knife | 1,708 / 1,571 | 0 / 0 | 0 (0) | 0 | 0 |
| 10 Shearwater | 2,392 / 2,096 | 15 / 13 | 40 (24) | 0 | 40 |
| 24 Secondhand Ghost | 1,716 / 1,544 | 0 / 0 | 0 (0) | 1 | 1 |

All 5,184 accepted battery launches cleared their own crest. Every outgoing line crossing occurred **after** original geometry; all 35 swept-sphere contacts also occurred after an original surface at the same radius. The remaining seven packet contacts were launch-only. No original strict ballistic gate admits a new failing shot signature relative to the old evidence (case, room, slot, kind, target, dial and trim). Outgoing centreline crossings fell from 55 to 30, packet contacts from 101 to 42 and ordinary incoming first crossings from 41 to one. No allowance was added for the residual cases.

All remaining strict cases are untrimmed locks. Slots are zero-based, positions in simulation-local metres. The target pairs below are `(X,Z)` with `Y=0`.

- **02:** Lookout slots 1 and 3, target `(0,65)`, Drive dial. Both hit the blue-black bow champlevé *after* original iron. Slot 1 reaches `Stern_iron` at 0.555639 m and the crest at 32.489158 m; slot 3 reaches `Hull_iron` at 0.488486 m and the crest at 25.734659 m. Both wound the rival drive.
- **10, Lookout:** Slot 0, `(±65,65)`, every dial except Keel; slot 0, `(0,65)`, ForeSail and AftSail; slot 2, `(0,65)`, Stern. Those 15 lines cross the bow after existing iron or shell. Slot 2, `(0,65)`, Hull brushes by width only. No launch overlap for these 16 shots.
- **10, Helm:** The measured launch packet touches for 24 Storm lances, all independently recast on the faceted 0.55 × 15 m orb. At `(-65,-65)` all seven dials cross on centre; at `(65,-65)` all except Keel cross on centre, and Keel brushes by width. At `(-65,0)` Stern, Keel and Drive brush by width. The seven launch-only contacts are Bow at `(-65,65)` and all except Drive at `(65,65)`. No centreline or moving-core sweep reaches the relief on these seven.
- **24:** Lookout slot 2, `(0,65)`, ForeSail dial. Tick 4 reaches `Stern_Hour_ChasedEdge` at 44.898099 m, then `Stern_window` at 45.084852 m. The gameplay wound is AftSail at `[-1.4815828,8.789616,-0.66326094]`, 20.4833 m straight-line from the crest crossing. This is a 0.186753 m visual advance over an existing window crossing, not a new stern wound.

## Separate diagnostics — not substituted for the strict tests

**Incoming width.** Across 6,338 non-grid paths the full measured core touches 40 times, including the Ghost centreline above. All 40 also touch the original mesh at the same radius and end in a simulated wound. On 05, 18 of 34 brushes precede `Bow_iron` by 0.018990–0.125536 m (13 guns, three lances, two lookouts); the other 16 follow it. Of those 18 first contacts, 17 lead to Bow wounds. The exception is `05.incoming_cores[29]`: crossing battery slot 6, kind 3, target `[-65,0,0]`, AftSail dial; the edge of the core meets RoseSilk 0.018990 m before iron, 27.143121 m of travel before AftSail. On 24, four of six brushes precede `Stern_brass` by 0.014016–0.087364 m: the strict Lookout shot plus slot 7 crossing stern, target `[65,0,0]`, AftSail dial, kinds 0, 1 and 3. All six register AftSail. Neither 02 nor 10 had an incoming core brush.

**Deliberate end grids.** Of 1,190 aimed probes, 43 crossed relief: 02/05/10/24 had 1/7/33/2 respectively. Of those, 28 reached relief first and 20 of the 28 registered no simulated hit. Eighteen of these 20 also crossed an original mesh. The only two with neither original mesh nor wound are 10's `[±1.5,8,21]` aims, crossing `Stern_Firewake_Umber` on tick 14. Both already existed in the control. The only new grid crossing signatures, 02 `[0.5,1,21]` and 05 `[-0.5,2,21]`, both register Bow. Do not count the deliberate probes as ordinary attacks.

**Flight optics.** The mounted meshes reproduced all 74 finite centreline crossings. Real Salvos at launch submitted 203,404 live triangles for 6,338 non-grid observations. The transparent cards overlapped relief on 122 launches (62 on 05, 60 on 10), of which 98 had no outgoing packet contact. These include full flash quads and transparent margins, not pixels or solid projectile widths. Only the measured reservations determine packet clearance.

## Checks that held

- 601,776 ship triangles and 20,924 crest triangles. All four GLBs match both HCR1 payloads and seat on the expected roots. Neutral bores, visual ports, trim/wakes, drives, deck, walk stops and 3,668 sight lines had no new blockage. The 23 scope overlays are over already-covered rival locks.
- 7,528 primary launches including 2,240 end-on battery trials yielded 6,755 wounds; 320 refused trim attempts emitted no shot. All 14 drive probes and all 244 repairs completed their checks across 4,481 distinct per-design deck outlets. No scanner, blade, ordinary scorch or unresolved repair-envelope contact remained.
- All 20 deliberate sail hits selected the intended curtain and covered the struck patch in the Flight cutout and both mirrored Unity skins. The worst Flight anchor difference from the rounded independent projection was below 0.000001 m. Keelwing's four lower-wing impact-to-rendered-cloth offsets are 0.03215–0.03865 m, previously 3.45017–3.93729 m under the inboard vertex search. The residual offsets are simulation-surface to rendered-surface distances, not anchor-placement errors.

CPU-only: isolated Roslyn simulation, full-size GLB/HCR1 geometry, actual Flight code and an independent Unity formula mirror. No engine, GPU, network, shared build, gameplay or asset write.
