# 106 · Wreck motion and surviving sail cuts

[Before / after](comparison.png) · [Original Stage-P findings](../Breakup/report.md) · [Reproduce](../../Tests/Breakup/README.md) · [Four production files](changes.diff) · [Stage handoff](stage-handoff.diff)

**All 14 breakup checks passed** on the recorded client: 501 offline WebGL draws and 78 saved frames/controls. [Audit](WebGL/audit.tap) · [Source hashes](WebGL/source.json) · [Positions](WebGL/samples.json) · [Cold entry](WebGL/reentry.json). The separate [strict Y-camera check](WebGL/strict.tap) still fails on this snapshot (150.55° / 150.60°; free view 0°). Camera and stage integration belong to the parent change.

|Measured in the Ghost replay|Stage-P|Updated Flight|
|---|---:|---:|
|Hull pivot, 1 s along 35.844 m/s impact velocity|0.579 m|35.802 m|
|Submitted Hull_iron vertex, same interval|0.501 m|35.724 m|
|Painted plates, same interval|35.961 m|35.961 m|
|Distance between hull pivot and sampled plate centre at 1 s|35.838 m|1.251 m|
|Fore-curtain radius at split / at air failure|0 / 0 m|1.916 / 1.916 m|
|Worst first-frame repair error across four live tier swaps|0.205 m|<0.001 m|

The wider observer submitted all seven sections. Across both views, **241 submitted moving pivots** matched independent packet position, velocity, time and local spread within 0.000126 m. The bow exits the close-up by +1 s. Turning off only the retained cut changed 1,143 pixels on impact and 1,141 on air loss (37 and 35 at distant detail); restoring it left zero changed pixels. Air loss stayed intact without a blast. No live scars, crew, wake, active repairs or animated cloth survived on a wreck. Five-second relaunch, the replacement’s next explosion and 30-second expiry passed.

## Ownership and handoff

Both clients share their existing plate release rule with a per-hull visual record. The impact sample wins, including a true stop. After a missed hit tick, only a recent live velocity from that hull can replace an erased velocity; a full 24-signal ring keeps its previous timing fallback. Interpolation on held packets is bounded to 0.1 s for big sections. The model moves in world space; navigation, camera root, crew sockets, authored spread and spin remain independent. Only sail contacts are copied, reprojected on the current rig, and retired on live repair, replacement, reset or expiry. No gameplay holes, jobs or new signals are created. Flight repositions the live exterior repair tool after the tier has changed; the deck outlet is unchanged.

**Full range cull requires the two constructor arguments in [stage-handoff.diff](stage-handoff.diff)**, tested in isolated copies, not applied here. This lets Wreckage retain numbers, not scene handles, when the whole rig is destroyed. [Flight cull replay](cull.json) removed the rig, returned at +5.1 s in all three branches, retained the cut and trajectory, emitted no second plates, then cleared the witness on replacement/reset. The [managed handoff](managed-handoff.log) similarly checked cull at 550 m, return at distant detail, then 120 m and expiry. A genuinely cold viewer cannot reconstruct deleted contacts or erased velocity. At +5.1 s the cold replay invented neither; subtracting only the recorded impact drift from the continuous path left ≤0.000008 m vertex error.

## Paired checks

- [Flight](flight.log): 13/13 real-GLB controls including sparse packets, event rollover, rotated motion, true stop, hidden/held draws, repaired contacts and clean replacement. [SceneShift](SceneShift.log): 232 poses, 80 real swaps and 1,368 wake checks. [CanvasWind](CanvasWind.log) and [SailTarget](SailTarget.log) passed, including 57 shots / 114 placements.
- [Managed tests](managed.log) · [measurements](managed.json): full C# 9 API compile against installed Unity references, then production simulation, Craft and Wreckage with the NativeLifetime scene recorder, **not a Unity render**. Four designs, 1,512 pivot/vertex checks (max 0.000661 m), 180 static tear checks, launch, expiry and unchanged serialized world. NativeLifetime constructor/crest cleanup and root-first disposal passed fault injection. The [32-fight handoff run](managed-handoff.json) recorded 1,280 actual exterior tool checks with zero anchor error, 124 splits, stable inter-round handles and zero teardown residue.
- [Plates](plates.log): 640 paired frames / 506,912 XYZUV vertices, max position difference 0.000489 m; zero managed plate-composition allocation in 2,048 stress samples. [FarTears](tiers.log): 2,978 hits per client through 290 → 291 → 226 → 225 m and repair. [Current inputs](tiers.json) differ at four design-02 contacts from the older archived commands. Holding the old simulation inputs fixed reproduced [all 19 receipts](tiers-archive.json) byte for byte with the updated renderers.

The original Stage-P evidence, managed tape, simulation sources, art and public builds were not modified. The WebGL replay used an in-memory local bundle and SwiftShader, no host, saves or live session.
