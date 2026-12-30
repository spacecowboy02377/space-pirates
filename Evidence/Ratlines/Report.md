# 04.4 • Rail-seated shrouds

**Recommend the isolated [rig.py patch](../../Tests/Ratlines/rig.patch) for integration review.** The gain is close to the rail: the crew now has a legible route from paired deadeyes to the fighting top. From a distance the rig reads as fewer, stronger lines, not a grid. No shared source, export or approved concept was changed.

**Inspect:** [Load paths, cut away](Load-paths.png) · [02 Keelwing](02-comparison.png) · [05 Silk Knife](05-comparison.png) · [10 Shearwater](10-comparison.png) · [24 Secondhand Ghost](24-comparison.png) · [Fleet distance](Distance.png). Left is existing, right proposed. Full plates show first steps, opposite side and silhouette in identical orthographic views. The cutaway deliberately hides unrelated parts. These are CPU renders of the exported triangles and embedded colours, not in-game captures.

## Why replace the old rig?

The ships already have five shrouds per side per large mast. The same sweep was reused across several different sail plans. The old straight crossbars span the whole bank, and the long fittings below the rail leave with the mast. On each mesh tier **22 of the 80 shrouds intersect intact sails** (02: 6; 05: 9; 10: 2; 24: 5). Sixteen miss their fighting top. A stricter direct-contact control also finds 78 heels outside rope radius of the hull in the first 1.8% of the line. That last check is of the rope core, not a claim that every original fitting floats.

**Construction.** Support the yard-bearing mast at its fighting top, rather than tying a moving yard end through canvas. Fit port and starboard leads separately to the sheer and rake. Use four tapered shrouds per bank, three on the narrower Silk Knife. Give 05 short outboard channel pins. Pair dark-faced, brass-rimmed deadeyes with two short lanyards; follow the first straight sheer pole with shallow sag between each pair of adjacent shrouds. Skip extra bright knots, dense net sheets and additional running lines. Scale and clearance take priority over reproducing every historical fitting.

## What passed

- **Contact:** all 60 stays in 16 banks meet the correct side rail or channel and platform on **both** tiers. Near: 386 levels at 0.550–0.606 m, 1,040 individual bays. Both endpoints of every bay touch the correct adjacent ropes. Triangle contact includes the actual reduced rail, not just a generator coordinate. Far: no treads, deadeyes or lanyards. The only surviving changed tubes are 60 stays and 12 pins. No reducer edits. [Joints](joints.json)
- **Sail clearance:** zero new shrouds intersect canvas. The conservative bound for all added ropework and fittings is 0.222738 m near, leaving 0.042738 m after the full 0.18 m wind allowance; 0.221702 m far at rest. No changes to sail or flag geometry, UVs or painted fabric. The far rigid atlas is rebaked normally.
- **Walking and firing:** the added geometry clears the walk volume by at least 0.53791 m. Seat/centre prisms and both captain handedness checks pass. Per tier, 7,744 successful simulated launches tested against real triangles, launch volumes and swept shot cores had **zero** contacts with the new work. The retired geometry had 386 near / 335 far visual contacts, not gameplay hits. Of 3,668 sampled sight lines per tier, none had a new frontmost obstruction or scope overlay. Behind other unchanged surfaces: 41 near / 36 far. These are sampled views, not all possible cameras. [Near](safety-near.json) · [Far](safety-far.json) · [Sight tests](sights.json)
- **Damage:** lower deadeyes and channel pins belong to their local Bow, Hull or Stern section. Upper blocks, lanyards and shrouds remain rigid with ForeSail or AftSail; no independent rope objects or stretched links across broken roots. Flight CPU replay moved all 20 sail panels, exercised 112 breakup frames across four hulls and 12,410 rigid parent/geometry checks. All 2,978 archived cuts matched through 290 → 291 → 226 → 225 m swaps. [Flight](replay.json)
- **Delivery:** 14 existing art, forge, delivery and LOD tests passed. C# FleetMesh loaded every near/far SCF2 with recording Unity stand-ins; Flight used its actual Three.js loader without GPU texture decode. The 46,217-byte anchors verified unchanged. Approved-file hashes and isolated input manifest checked. [Loader](loader.json) · [Logs](logs/) · [Checksums and totals](receipt.json)

## Cost and distance

| Hull | Near triangles, old → new | Far triangles, old → new | Opaque batches near / far, unchanged |
|---|---:|---:|---:|
| 02 Keelwing | 145,854 → 147,882 | 10,596 → 10,268 | 46 / 19 |
| 05 Silk Knife | 130,980 → 132,588 | 10,416 → 10,048 | 43 / 15 |
| 10 Shearwater | 157,740 → 160,732 | 10,628 → 10,228 | 41 / 15 |
| 24 Secondhand Ghost | 167,202 → 169,358 | 11,880 → 11,540 | 45 / 16 |
| **Fleet** | **601,776 → 610,560 (+1.46%)** | **43,520 → 42,084 (−3.30%)** | **175 / 65** |

Mesh payload: +528,672 B near, −99,240 B far. No new material, texture slot, base texture memory or shader. Batches are model counts, not total GPU submissions. Per-hull acceptance limits: near <+2.5% triangles and <+3.5% vertices; far fewer triangles and vertices than before, <12,000 triangles and <800,000 SCF2 bytes. Bounds and support extrema in 26 directions match the original on each corresponding tier.

**Distance check:** nine views at 170, 128 and 80 px per hull (4×4 supersampling at 170, area-filtered down). Across [216 matched original/proposed projections](direct-comparison.json), coverage IoU averaged 0.98720 near / 0.98810 far; minima 0.95614 / 0.95981. The [108 production near/far comparisons](bench/Art/ShipLOD/metrics.json) averaged 0.97170, minimum 0.95354; worst common-sail RGB error 4.679/255. Floors: coverage >0.95; common-sail error <8/255.

**Noise check:** four half-pixel sampling phases at 170 px estimate sensitivity to subpixel motion. Mean RGB phase deviation fell from 10.3134 to 10.2822 near and 6.6905 to 6.5420 far; all four far results improved. Per-hull mean increase limit: 2.5%. This is a static proxy, not proof of temporal stability. **Remaining release gate:** inspect the combined art in motion under normal Flight and HDRP antialiasing, at both switch distances, and profile the real passes. No Unity launch, GPU timing or Blender sign-off here.

[Reproduce and merge safely](../../Tests/Ratlines/README.md). Only the source patch is a candidate for integration; never promote the bench exports.
