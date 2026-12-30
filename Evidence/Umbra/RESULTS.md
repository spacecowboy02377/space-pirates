# Umbra · solar transit

The Flight renderer now attenuates only the direct sun reaching a surface in Earth's shadow. The cut is a ray/sphere test with a finite 0.533° solar diameter and a circular-segment transition. It does not dim emissive paint, lanterns, engines, other direct lights or the entire image. The Unity path uses a shadow-only disc oriented normal to the key; the shaded Earth remains visible but is not a second caster. No simulation, steering or resource rules changed.

## Verification

- `node Tests/Umbra/sun.mjs` · RTX 3080 / ANGLE D3D11. 15 cuts of 501 samples across three orbits and five rotations. Peak visibility error fell from 1 to 0.00004773. Full daylight and non-solar light controls matched. See `before-sun.log` and `after-sun.log`.
- `python -B Tests/Umbra/native.py` · managed geometric check: 384 disc triangles, maximum silhouette error 32.334 mm, 1,332 test rays for each of three sky choices. See `before-native.log` and `after-native.log`. Not a native shadow map or a guarantee about cascade range.
- `Tests/Umbra/Circuit.cs`: actual 4-seat game, no raid, helm forward input; the two frame files agree. Times below include the simulation's acceleration and winds; different trim or manoeuvres change them.

| Hull | One circuit (s) | Shadow (s) |
|---|---:|---:|
| 02 | 161.33 | 42.37 |
| 05 | 148.60 | 38.10 |
| 10 | 185.33 | 48.17 |
| 24 | 171.00 | 44.27 |

`node Tests/Umbra/voyage.mjs Evidence/Umbra/frames.json Evidence/Umbra/WorldFresh Evidence/Builds/Stage-UmbraB/Flight` replays source with staged assets into a new directory. `WorldA` exposed an invalid fixed projected-area assumption on 05. `WorldB`/`WorldC` compare the actual receiver with the sun active vs physically off instead; all 36 night hull/deck/cabin pairs agree exactly. Overall: 84 pairs, four designs, seven views and three quality levels.

[TransitB/Eclipse.mp4](TransitB/Eclipse.mp4) is a silent, HUD-free Flight replay using the earlier UmbraA assets. `python -B Tests/Umbra/film.py Evidence/Umbra/TransitB --check`: 480 distinct 1920×1080 frames at 30 Hz, four 4-second excerpts, 52 source-to-film comparisons, maximum RGB MAE 1.633. Not a native Unity capture or frame-rate benchmark.
