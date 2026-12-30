# The privateer’s mark · upper deck, Flight 04.3

**Hand off [Quarterdeck.patch](Quarterdeck.patch) only.** 5,191 bytes, 50 lines added / 8 removed in the weather-deck section of `Unity/Assets/Scripts/Art/Compartment.cs`. No change was applied to the shared project. Tested by applying the patch in a second fresh copy and re-exporting both arms. Use `git -c core.autocrlf=false apply --no-index --check Evidence/QuarterdeckTrim/Quarterdeck.patch` from the project root to validate without writing. Preserve LF. When integrating, regenerate the deck via the existing Fitout exporter in private staging; do not copy the lab’s source tree or replace anyone’s cabin output.

[Foredeck and stern](proof/Quill.png) · [Hatch and damaged deck](proof/Hatch.png) · [At the socket](proof/Service.png) · [Full frames](proof/Frames) · [Locked and fitted study](Review/Locked-Fitted.jpg)

## Close-up read

- **02 Keelwing:** the turquoise jewel and needle read cleanly against the dark dial. The airlock compass already shares that contrast; the expanse ahead of it lacked a similar edge treatment.
- **05 Silk Knife:** the swept scroll and narrow waist work because the negative spaces stay open. Tall tackle or another row of posts would crowd the aft lookouts on this hull.
- **10 Shearwater:** the faceted crown, ruby centre and alternating dark ribs and gilded edges are the strongest precedent for the angular, dark-backed quill inlay.
- **24 Secondhand Ghost:** its red timber and gold gallery carry a tighter ornamental rhythm. The pale twin lines remain distinct on that warm ground. The two flush three-slit drive banks and all exterior art stay as approved.

The shared deck already has a compass, amber marks, working outlets, cargo and coiled hawsers. Rather than add another emblem in the walking lane, the new fillets follow both sides of the existing marks. Four low, rail-strapped assemblies lead paired hemp falls through brass keepers, iron mortises and steel pins in oak-lined channels. The unused space is beside the sockets, not over them. Continuous straight runs pay for part of the geometry. No new signal colour, light, texture or moving object.

## Measured costs

| Flight deck | Released | Patch | Change |
|---|---:|---:|---:|
| Fittings / cylinders | 635 / 45 | 677 / 45 | +42 / 0 |
| Triangles | 9,960 | 10,464 | +504; 36 under 10,500 |
| Vertices | 18,660 | 19,668 | +1,008 |
| Indexed geometry arrays | 656,880 B | 692,160 B | +35,280 B |
| Material runs / merged meshes | 7 / 7 | 7 / 7 | 0 |
| Export JSON | 101,048 B | 108,612 B | +7,564 B |
| gzip level 9 comparison | 6,898 B | 7,828 B | +930 B |

No new draw calls in any of the 14 pairs. Visible deck: +1,008 submitted triangles including shadows (+0.20–0.24% of the measured whole frames). Helm: zero change. Buffer bytes count typed arrays, not driver memory. The gzip comparison is not an assertion about transport. On RTX 3080 / ANGLE D3D11, held hatch colour + shadows only, 32 order-balanced blocks each: median B−A was −0.448 ms, but A/A control was −0.594 ms with median absolute difference 1.284 ms. **Timing is inconclusive**, not a speed or FPS claim. [Counts](proof/measurements.json) · [Queries](proof/Frames/timer.json)

## Checks and limits

- [Before](proof/before/export/deck.json) and [after](proof/after/export/deck.json) are genuine Fitout outputs. Baseline equals the published JSON; cabin and robot exports match both the release and each other. Only the private Compartment and its deck export/site copy differed. [Pair hashes](proof/pair.json), [60 inputs before](proof/inputs-before.json) and [after](proof/inputs-after.json), including all 26 locked images, match as expected.
- Both arms passed unmodified Fitout including the actual tapered `World.Walk` bounds, socket and watch checks, and compiled against the installed managed Unity/HDRP references. Eight brass quills seat in the trim. The nearest new fitting clears the outer socket rim by 120.9 mm. The new tackle tops out at 2.099 m, below boot level (2.10) and repair projection (2.12).
- Each arm completed 16/16 real offline approaches, E claims, robot handoffs and finished repairs: four sockets on each of 02/05/10/24. World, UI and 59 station records match byte-for-byte. No changes to authority, controls, collision, HUD or stations.
- Flight WebGL High, 1920×1080, eight history samples, fixed replay time and debris seed. Ten deck pairs and four helm controls, no painted changes or custom camera. Across 47 intercepted local files per arm only `hull/deck.json` differed. Helm screenshots are byte-identical. HUD text, scope pixels, camera and visible depth-tested marker masks match in every pair. At the socket the warning ring retained 2,057 pixels and the subsequent robot 6,347 pixels. The simultaneous leak / active repair on 24 retained 2,087 / 8,355. [Capture metadata](proof/Frames/readings.json)
- **Pre-existing test failure:** unmodified `Tests/StationArt/Check.cs:115` fails in both arms after the same 59 witnesses: 96,000 managed bytes per 1,000 draws with room forced to deck at retained helm z = −10. Separate direct `Nearby` and `PostOwner` probes each reproduced that count at lookout slot 1; at actual hatch z = 0, station draws allocated 0. Independent reset, recovery and disposal checks passed. This is not a green StationArt suite. [Stock log](proof/before-managed.txt) · [Candidate log](proof/after-managed.txt)

No native Unity rendering, Editor, host or saved world. See [offline replay instructions](../../Tests/QuarterdeckTrim/README.md).
