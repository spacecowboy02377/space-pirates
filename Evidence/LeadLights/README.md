# Leading lights · Flight after 04.1

[Paired stills](Sightlines.jpg) · [Direct3D results](result.json) · [Independent watch replay](sight-ivyeepk2/result.json) · [How to repeat](../../Tests/LeadLights/README.md)

The gunner saw the port’s red navigation lane laid across the target ([field capture](../Release041/Frames/Crew-Gunner.png)). The ship was in combat. A barred signal already suppressed the normal approach guidance, but its red stop mesh appeared to **all** seats with an outside view. Both renderers now show the moving lane only to the captain at the helm. Red warning lamps still flash on the physical port for everyone who could see them before. No change to physics, docking, post positions, timers, or depth testing.

## Incoming · High, 1600 × 900

Actual Raid opening: an in-memory captain and remote lookout, 30 Hz rules, every third tick sent. Flight’s Ocean, Readout and normal optics rendered the same camera and packet sequence with and without the old gate routine. Each run also has a control omitting only the incoming projectile. Records include the pre-shot null test. Flight WebGL on RTX 3080 / D3D11 is **not** a Unity capture.

| Lookout on | Gate crossed the round’s head ray, out of 15 | Clear in-viewport samples not behind the HUD, out of 13 | Strong samples, out of 13 |
|---|---:|---:|---:|
| 02 | 13 → 0 | 0 → 13 | 5 → 13 |
| 05 | 1 → 0 | 12 → 13 | 12 → 13 |
| 10 | 3 → 0 | 10 → 13 | 12 → 13 |
| 24 | 9 → 0 | 4 → 13 | 9 → 13 |

Each hull’s remaining two ticks are still behind a control and then offscreen. No projectile was drawn over UI. Strong here means at least four pixels changing ≥60/255 in any RGB channel inside a 12 px head radius. This tests the signal, **not** human reaction time. Keelwing ticks 668–670 went from no strong pixels to 174, 239 and 327. All projected positions, scope hashes, head geometry and simulation frames agree. Each comparison shares input hashes except `src/berth.js`.

[Before](before-raid-02-672-on.png) / [after](after-raid-02-672-on.png) · [raw old](before-records.json) / [new](after-records.json) · [pixels old](before-measurements.json) / [new](after-measurements.json)

## Outgoing · Lean, 1280 × 720

[First image](Sight/near-laser-original.png) / [corrected](Sight/near-laser-corrected.png) · [Four comparisons](Sight/result.json)

A second, independent .NET peer replay fires a laser, shielded laser, wide repeater and cannon using normal controls. The same live scene swaps only the archived and current gate draw routine. Port graphics changed 43,205 to 47,099 pixels in these gun cameras. At Δ ≥4, zero differences vs the old shot with just its virtual gate suppressed. Returning from a helm sight to the gun is clean, the exact lamp tint matches, and the actual tracked helm view is unchanged in all four samples. The pilot gate has a nonzero footprint in every case; physical lanterns and solids are not toggled off during the game.

## Rules and limits

- [Before](Before/source.json) / [after](After/source.json) · All 392 Mooring rows are identical, including 216 docking decisions (140 refused), 144 shop attempts, return and order cases. Frame digest `778fd945155d7b985ca5c411017b138ff37ae72c707f01b20200b4f90bb04c4c`.
- [Managed and JS checks](Checks.txt) · initially failed for locked Gun in both clients. Now 46 signals, 600 shader input comparisons, 296 yaw/hull combinations, seven CPU projections and 12 physical cap contacts pass. Managed Unity/HDRP API validation, not native pixels.
- The first gunner experiment used an obsolete recording without `aimLocal`. It was replaced by a live C# fixture. A second scene object in another draw order differed by four helm pixels in one run. We now hold draw order constant and switch only the method. A separate D3D11 watch rerun failed the pre-shot null test on 10; it wasn't used. The completed D3D11 comparisons above and a separate [SwiftShader replay](sight-ivyeepk2/after-records.json) passed without loosening the null test. Do not interpret small pixel counts as hardware-independent constants.
