# Silk Knife / fitted swallow and kris

**All six recorded bronze-first obstructions cleared.** The wings flare below the traverse and resume as two pointed streamers above it. The side braid starts above the rear packet. The serpentine blade keeps its honed fuller; the forked tail now follows the actual two triangles of each sloping facet. [CPU proof](../../Art/Heraldry/05/proof.png) · [GLB](../../Art/Heraldry/05/05.glb)

## Measured at the launch point

Simulation-local `[0, 3, 21.350527]` m, untrimmed, tick 0. For each unrounded [recorded segment](../../Tests/KrisFit/recorded.json) the first iron intersection still matches the original part, hit point and path distance. The new relief is missed entirely, not merely moved behind the iron. Last column is the exact segment-to-triangle distance less the 0.275 m radius.

| Target X (m) | Dial | Old bronze (m) | Unchanged iron (m) | New spare clearance (m) |
|---:|---|---:|---:|---:|
| -65 | Hull | 0.450042 | 0.494474 | 0.110409 |
| -65 | Keel | 0.458318 | 0.503448 | 0.072316 |
| -65 | AftSail | 0.461275 | 0.506963 | 0.147292 |
| +65 | Hull | 0.450036 | 0.494418 | 0.110413 |
| +65 | Keel | 0.458310 | 0.503361 | 0.072326 |
| +65 | AftSail | 0.551230 | 0.598055 | 0.147286 |

The minimum margin against a conservative 0.275 m-radius capsule spanning **8 m in both directions** at all 56 helm locks was 0.068649 m. Neutral axial margin increased from 0.092437 to 0.147083 m.

## Full 05 trace

[Before](before.json) · [After](after.json). Both runs used 1,708 launches, 1,571 simulated impacts and 80 refused requests. The full run checks new as well as previously recorded intersections. Categories overlap.

| Check | Before | After |
|---|---:|---:|
| Own lance (crest first) | 10 (6) | 0 (0) |
| Own lookout / battery | 12 / 0 | 0 / 0 |
| Projectile width or launch envelope | 56 | 0 |
| Original Flight lance mesh at 56 launches | 42 | 0 |
| Ordinary incoming crest first | 9 | 0 |
| Flight scorch mesh contacts | 1 | 0 |
| Deliberately aimed grid crossings, 238 shots | 11 | 7 |
| Scope overlays on already blocked locks | 18 | 4 |

No newly blocked sight in 889 samples. Of the 7 remaining deliberate grid intersections, 6 reach trim first. A visible fitted casting is still a surface when specifically targeted. This is sampled geometry, not a promise about every wind, bearing or animation.

Flight switched from `Debris.shots` to `Salvos` during the check. The original closed launch mesh is tested with Flight’s `orb` and recorded 0.55 × 0.55 × 15 m scale, both ends included. Replaying it against the SHA-identical original reproduced all 42 contacts measured with the earlier live renderer. The new `Salvos.draw` transparent effect cards intersect on 56/56 original and 56/56 revised launch poses. This separate measure counts whole submitted triangles including transparent margins, not opaque pixels or projectile collisions. Scorch checks use live `Debris.sync` geometry.

## Mount and reproduction

- Blender triangle BVH: 25 closed components, 23 keyed directly into `Bow_iron`, two seated via other pieces. No folded shells. Only `Bow_iron` and `Bow_brass` contacted. 5,306 triangles, five opaque finishes. Regeneration was byte-identical.
- 05 accessory SHA-256: `1cef822c02d91a0326d32aeca26d950f741c80a33fd42d7514949375a7542fec`
- Unchanged web hull SHA-256 before and after: `e9df934ee6812b3185597f30cc29683861d33b1319c606af9650cd0e56243778`
- From the game root: `python -B Art/Heraldry/05/generate.py`, `python -B Tests/KrisFit/replay.py --full`, `python -B Art/Heraldry/05/render.py --mount-only`. Replace `--mount-only` with `--compact` for the small CPU proof. Without `--full`, replay uses only the archived segments and launch poses.
- The trace uses the original CrestSafety routines with a disposable private Roslyn output under `Evidence/KrisFit`. No Unity editor, shared build, global crest compilation or gameplay change. This verifies the local GLB, not a baked client.
