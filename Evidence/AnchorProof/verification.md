# Fleet anchor proof — CPU/.NET 8

From `D:/space pirates` in Git Bash, pass an existing private scratch parent:

```bash
bash Tests/AnchorProof/verify.sh "$TMP" --managed
```

`--managed` adds Wakes, CanvasWind and Salvos using the existing managed references. Omit it for the pure .NET/recording-loader suite. The script selects the installed SDK 8 from `Tests/AnchorProof/global.json`, uses only local restore sources and deletes its isolated build/trace directory on exit. The default SDK 10 could not resolve the offline net8 targeting packs (NU1101). Neither run requires launching Unity. The recording loader uses this game's absolute `D:/space pirates` resource root.

## Findings

- The compatibility warning in `Evidence/Geometry/verification.txt` referred to an older binary. Before this change a fresh `AnchorCheck` already passed the measured locks and rejected the old `[0,11,6]` fore aim. It still trusted the exported panel set, sample IDs and areas. Supplying the genuine opposite Forescythe face 1226 with its reversed normal in **both** JSON records passed; the new checker selects face 314 directly from SCF2 and rejects the substitution. Added independent one-sided area, centroid, bounds, winding, UV, layer and transformed `World.Aim` checks. Shearwater's stitched ribs mean winding pairs cannot be inferred by halving every index buffer.
- Missing Keelwing wing, incorrect Silk Knife gallery mesh, wrong Shearwater gun slot or cloth area, absent trim, wrong Ghost UV and a 1 mm Ghost trim-exit shift all passed the baseline CLI. Each now exits 1 on an isolated copy; the real fleet exits 0. The reusable suite rejected all 117 corruptions in memory after checking each real hull unmodified.
- 175 batches, 495,173 vertices and 601,776 triangles matched the GLBs after X reflection, UV flip and winding reversal. This tests the packed binary geometry in .NET, not Three.js or rendered pixels. All 32 guns, 4 lances, 16 lookout seats, 8 measured sail locks, 16 trim exits and 8 primary drive impacts passed.
- Geometry: 20/20 exterior cloth contacts. 44,368 two-sided probes attempted, not a hit count. Minimum area coverage within 50 cm was 98.86% upper and 84.54% lower; unchanged requirements 95%/80%. All builds below were clean. Input SHA-256 comparisons before and after matched for the four SCF2/GLB pairs, `fleet.json`, `Guns.cs` and `CombatGeometry.cs`. No generators, game/asset edits, installs, editor, GPU or network tests.

## Captured run (exit 0)

```text
8.0.408

== Tests/AnchorProof/AnchorProof.csproj [proof] ==


    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:03.39
02 ForeSail: Curtain_Forescythe face 314 OK
02 AftSail: Curtain_Moonwake face 310 OK
02 Keelwing: SCF2 OK; 8 guns (mesh), 4 lookouts, lance OK; seat to port 1.861-2.709 m; fore and aft cloth locks, 4 trim jets, both drive impacts OK
05 ForeSail: Curtain_Razor face 269 OK
05 AftSail: Curtain_Scimitar face 314 OK
05 Silk Knife: SCF2 OK; 8 guns (mesh), 4 lookouts, lance OK; seat to port 1.702-2.325 m; fore and aft cloth locks, 4 trim jets, both drive impacts OK
10 ForeSail: Curtain_AmberKnife face 555 OK
10 AftSail: Curtain_SunShred face 551 OK
10 Shearwater: SCF2 OK; 8 guns (mesh), 4 lookouts, lance OK; seat to port 2.469-3.626 m; fore and aft cloth locks, 4 trim jets, both drive impacts OK
24 ForeSail: Curtain_Violet face 818 OK
24 AftSail: Curtain_PixelSkull face 820 OK
24 Secondhand Ghost: SCF2 OK; 8 guns (mesh), 4 lookouts, lance OK; seat to port 3.006-3.893 m; fore and aft cloth locks, 4 trim jets, both drive impacts OK
02 SCF2/GLB: 46 batches, 116636 vertices, 145854 triangles matched
05 SCF2/GLB: 43 batches, 115145 vertices, 130980 triangles matched
10 SCF2/GLB: 41 batches, 125471 vertices, 157740 triangles matched
24 SCF2/GLB: 45 batches, 137921 vertices, 167202 triangles matched
AnchorProof: 117 rejected, 0 bad exports accepted

== Tools/Anchors/AnchorCheck.csproj [loader] ==


    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:02.26
2: 46 batches, 145854 faces, 8 curtains
5: 43 batches, 130980 faces, 4 curtains
10: 41 batches, 157740 faces, 2 curtains
24: 45 batches, 167202 faces, 6 curtains

== Tests/Geometry/Geometry.csproj [Geometry] ==


    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:01.91
Gunnery / .NET 8.0.21 / Microsoft Windows NT 10.0.22631.0
65 m broadside: Drive 42 at (5.00,-1.55,-18.21); ForeSail 24 at (-1.31,10.55,12.17)
02 PASS: 8 guns + lance, both drive mouths, transom gap, 65 m locks from both sides
02 8/8 cloth contacts near individual curtain anchors
  Curtain_Moonwake             1440 probes  156.43/156.43 m²  100.00%
  Curtain_Topsail              1440 probes   96.17/ 96.17 m²  100.00%
  Curtain_Royals               1440 probes   59.50/ 59.50 m²  100.00%
  Curtain_Forescythe           1824 probes   80.29/ 80.30 m²   99.98%
  Curtain_WingForePort          720 probes   66.37/ 78.51 m²   84.54%
  Curtain_WingAftPort           720 probes   86.86/102.15 m²   85.03%
  Curtain_WingForeStarboard     720 probes   66.37/ 78.51 m²   84.54%
  Curtain_WingAftStarboard      720 probes   86.86/102.15 m²   85.03%
Drill 02 -> 05: Drifting, Drive 42 at (-4.35,-0.78,-20.40), hull 100
05 PASS: 8 guns + lance, both drive mouths, transom gap, 65 m locks from both sides
05 4/4 cloth contacts near individual curtain anchors
  Curtain_Jib                  1824 probes   59.07/ 59.26 m²   99.67%
  Curtain_Razor                1824 probes  109.89/109.89 m²  100.00%
  Curtain_Scimitar             1824 probes  137.21/137.21 m²  100.00%
  Curtain_Stiletto             1824 probes   40.86/ 41.11 m²   99.38%
Drill 05 -> 10: Drifting, Drive 42 at (-3.44,-0.69,-20.64), hull 100
10 PASS: 8 guns + lance, both drive mouths, transom gap, 65 m locks from both sides
10 2/2 cloth contacts near individual curtain anchors
  Curtain_AmberKnife           3732 probes   67.48/ 68.08 m²   99.12%
  Curtain_SunShred             3692 probes   85.49/ 86.08 m²   99.31%
Drill 10 -> 24: Drifting, Drive 42 at (-5.00,-1.44,-19.96), hull 100
24 PASS: 8 guns + lance, both drive mouths, transom gap, 65 m locks from both sides
24 6/6 cloth contacts near individual curtain anchors
  Curtain_PixelSkull           3756 probes  200.63/200.63 m²  100.00%
  Curtain_StaticCrown          3756 probes   84.96/ 85.43 m²   99.45%
  Curtain_Violet               3752 probes  135.79/135.79 m²  100.00%
  Curtain_Flash                3780 probes   63.46/ 63.46 m²  100.00%
  Curtain_Afterimage           3756 probes   59.04/ 59.24 m²   99.66%
  Curtain_Cache                1824 probes   46.56/ 47.10 m²   98.86%
Drill 24 -> 02: Drifting, Drive 42 at (-3.88,-3.18,-20.98), hull 100
Geometry PASS

== Tests/ArcSafety/ArcSafety.csproj [ArcSafety] ==


    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:01.90
Actual muzzle velocities: 512 fired, 1024 refused, 0 outside .12, 0 refusals with side effects; minimum outward dot 0.120619.
Crossing targets: 4 neutral launches, 12 rejected lead solutions retried with outward trim.
Followed 8 alternate station recommendations at the edge of traverse.
PASS ArcSafety

== Tests/GunDirector/GunDirector.csproj [GunDirector] ==


    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:02.15
PASS measured ranges and flight times: 144 live launches
PASS 265 live traverse/range probes
0: 235m ~1.6s · Wind L12m U4m · Lead L12m | measured miss 1.1, 4.2m
1: 235m ~2.0s · Wind L7m U2m · Lead L17m | measured miss 10.5, 2.7m
2: 235m ~0.8s · Wind L6m U2m · Lead L6m | measured miss 0.6, 2.0m
3: 235m ~0.5s · Wind L5m U1m · Lead L4m | measured miss -0.2, 1.4m
4: 235m ~1.1s · Wind L4m U1m · Lead L8m · Guns: starboard | measured miss 5.0, 1.6m
PASS 60 crosswind flights (56 contacts), worst transverse error 1.21m
PASS 144 helm turns followed by live fire (crossing targets, full/damaged rigs)
PASS eligibility, visibility, snapshot parity and read-only orders
PASS 40 live sightlines including fields and nonblocking allies
PASS changing solar wind, range rate, close drift and shield
PASS vertical sights, shot life and locked helm

== Tests/Wakes/UnityCheck.csproj [wakes] ==


    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:02.56
02: Unity managed positions, axes, slits, size, animation, signed inputs and shutdown OK
05: Unity managed positions, axes, slits, size, animation, signed inputs and shutdown OK
10: Unity managed positions, axes, slits, size, animation, signed inputs and shutdown OK
24: Unity managed positions, axes, slits, size, animation, signed inputs and shutdown OK

== Tests/CanvasWind/Check.csproj [wind] ==


    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:03.24
20 managed SCF2 panel responses passed
02: 0.17201 m; area within 50 cm 92.72% rest / 92.83% peak; {"runs":1200,"bytes":0,"medianUs":85.9,"p95Us":158.8}
05: 0.16501 m; area within 50 cm 99.87% rest / 99.86% peak; {"runs":1200,"bytes":0,"medianUs":18.900000000000002,"p95Us":35.800000000000004}
10: 0.16564 m; area within 50 cm 99.24% rest / 99.25% peak; {"runs":1200,"bytes":0,"medianUs":31.700000000000003,"p95Us":35.800000000000004}
24: 0.17330 m; area within 50 cm 99.80% rest / 99.81% peak; {"runs":1200,"bytes":0,"medianUs":53.400000000000006,"p95Us":104.4}

== Tests/Salvos/Check.csproj [salvos] ==


    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:02.04
52 real shots, all measured guns/lances and lookout seats; max path error 0.0305 mm
141 snapshots at 10 Hz, five ammunition types: max path error 1.023 mm, max bend from straight 1.857 m
Shot, subframe, stale, reset/reuse, cabin, market, point-blank, sight, sidearm, rewind OK
96 rounds: 15040 vertices / 7520 triangles / 300800 upload bytes; managed compose 0.2631 ms, cold snapshot 0.0971 ms; 0 managed B in 2000 draws
Moving 0: 17.39 m/s at launch, 20.91 m to impact, impact +33 ticks, 31 comparisons, max predicted error 0.77 mm
Guided dropout: 100 ms prediction cap, stale hidden, 1/4/7 observed history ticks on recovery
Moving 1: 16.43 m/s at launch, 25.18 m to impact, impact +42 ticks, 40 comparisons, max predicted error 24.21 mm
Moving 2: 17.39 m/s at launch, 10.53 m to impact, impact +17 ticks, 15 comparisons, max predicted error 1.53 mm
Moving 3: 16.43 m/s at launch, 5.74 m to impact, impact +10 ticks, 8 comparisons, max predicted error 10.89 mm
Moving 4: 16.36 m/s at launch, 11.16 m to impact, impact +19 ticks, 17 comparisons, max predicted error 0.74 mm
```
