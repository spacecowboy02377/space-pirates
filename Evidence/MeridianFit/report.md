# 02 Keelwing — Meridian Bird bow fit

**All 31 original incoming segments now clear the ornament.** The existing Bow wounds still occur. The ornament has no gameplay collider, and the test never moves an impact or suppresses a damage effect.

[CPU comparison at equal scale](comparison.png) · [Finished proof](../../Art/Heraldry/02/proof.png) · [Results](results.json) · [Original replay](baseline.json) · [Frozen witnesses](witnesses.json)

The previous breast and astrolabe sat directly across the end-on wound band at Z = 20 m. The new neck curves up and to port beneath the existing spar, the shoulders sweep back onto both cheeks, and the full-diameter astrolabe rides the sloped lower cutwater. Two gilt arms join the inner feathers to its suspension eye. The black iron between the breast and the dial belongs to the original hull. The hooked bill, paired engraved wings, throat star, dial, sighting vanes, five opaque finishes and single identity `Bow_KeelwingMeridian` attachment remain. No hull geometry was cut or copied into the kit.

## CPU replay against source meshes

| 02 population | Original | Refit |
| --- | ---: | ---: |
| Ordinary incoming crest-first crossings, 1,474 paths | 31 (20 battery) | 0 |
| Same paths, finite swept cores with the larger client radii | 85 | 0 |
| Actual Flight scorch mesh, 950 non-sail ordinary impacts | 141 | 0 |
| Open Flight damage ring at those impacts | 133 | 0 |
| Ordinary analytic candidates, Flight / Unity | 143 / 140 | 0 / 0 |
| Own lookout centreline crossings after existing hull | 5 | 2 |
| Own launch-pose overlaps / first obstructions | 0 / 0 | 0 / 0 |
| Deliberately aimed end-grid crossings, 238 paths | 2 | 1 |
| Actual Flight scorch / ring at 87 grid non-sail impacts | 13 / 12 | 5 / 4 |

Minimum separation from the **31 saved unrounded tick segments** is 0.755295 m. For the report's `cross_Bow` slot 0 cannon at `[-65,0,10.185935]`, the old crest crossing `[-0.380283,-0.426497,20.045216]` precedes the simulated Bow hit. The same finite segment now clears the mesh by 1.017749 m. Across all ordinary replay paths the smallest remaining gap after subtracting the swept spherical core radius is 0.166936 m. This checks width, not a claim about the long cosmetic projectile trail at every animation frame.

**Residuals kept visible.** The original two grid segments clear. A different deliberate grid shot now meets the gilt neck at `[0.518732,1.033427,20.549718]`, 0.551 m before a real Bow wound `[0.52201766,0.9974352,20]`. The five deliberate scorch contacts lie on that same Y ≈ 1 m row; four also touch the open ring. These are intentional shots into the carving, not shots that miss the simulation hull. The two remaining outgoing Drive-dial lookout paths are the original slots 1 and 3: `Stern_iron` at 0.555639 m precedes the wing at 32.489158 m, and `Hull_iron` at 0.488486 m precedes it at 25.734659 m. Both also touch the width envelope; neither overlaps a launch pose. No new obstruction on 889 sight lines. The four unrelated lower-curtain tear-placement misses remain outside this asset change.

## Shape and provenance

- 5,498 triangles (was 5,450), 5.380 m span. The local proof verified closed oriented shells, all pieces tied to the hull, 749 seating triangles and no intersection with protected lamp, thruster or deck meshes. Neutral weapon and propulsion reserves, the walking prism, deck actors at the sampled stops and scanner checks passed. The direct Bow seat found by the source audit is `Bow_brass`.
- [Equal-camera depth coverage](coverage.json) rose from 122,111 to 128,929 samples at 5° and 105,854 to 114,499 at 34°. Same hull, lighting, scale, projection and culling in each pair; no pasted overlay.
- `Art/Shipyard/Web/02.glb` stayed at SHA-256 `9187d9857d3e3d88d130d77aeae3fb134aa9303e5f0201f828a49fa910ddb621` (145,854 triangles). The [archived original crest](original.glb) matches the source SHA-256 in the original CrestSafety report. Refit SHA-256 `da0b547688205d902254a763146b39a58485f07eafe400257b972d44380a9df9`.

## Reproduce from the game root

```sh
python -B Tests/MeridianFit/check.py                  # archived witnesses only
python -B Tests/MeridianFit/check.py --full           # live isolated simulation and Flight meshes
python -B Tests/MeridianFit/compare.py                # equal-view depth comparison
python -B Art/Heraldry/02/proof.py                    # topology, seating and finished plate
python -B Tests/MeridianFit/check.py --full --baseline # expected failure on archived original
```

`--full` uses the existing CrestSafety trace and geometry helpers read-only, with disposable Roslyn output redirected to this evidence directory. It verifies the actual ship GLB against the corresponding SCF2 and reads the source crest with simulation-X reflection. The Node probe independently loads both source GLBs through Three, recasts the finite segments and intersects the real Flight `Debris` burn and open-ring triangles on both sides. Its original hits reproduce the same 141 recorded scorch identities, not merely the same count. The Unity scorch check is an analytic envelope, not an engine run. These samples do not cover every player aim, deformation or angle. No shared audit artifacts, baked crests, gameplay sources, Unity editor or published builds were used as write targets. Global bake and client-payload parity belong to the parent integration pass.
