# Stern watch · cutaway and player marker

[Before and after: same camera and parties](Watch.png) · [Full-crew lighting](../Binnacle/RESULTS.md) · [Flight 04.5](../Release045/RESULTS.md)

On the weather deck, a high stern can hide a defender completely. The cutaway removes the gallery from that view on the occupied ship only. It keeps planks, rails, the wheel, repair points and a brass bearing ring at the watch. The helm, a second vessel of the same design and distant and damaged versions do not share an edited index buffer. There is no change to aiming, movement, hit tests, armament, health or the locked source models. The stern watch still has an accessible approach; the ornament isn’t a new interaction target.

## What was measured

With the two parties still engaged, the visible defender mask behind the stern went from **0/696 to 696/696** pixels against the vessel on each hull. Looking back from the attackers’ side, the selected opponent went from 0, 100, 0 and 0 of 138 pixels to **138/138** on all four designs. These are unlit coverage passes, not a measure of contrast. Over the 28 views at 960 × 540, the minimum own/target coverage was 98.52% / 99.27% against the ship alone, 57.89% / 73.35% when other crew could also obscure them. The full-colour images are separate unmodified crops. The projection and HUD were unchanged across the 192 cutaway comparisons.

The second aid is a cyan chevron on the local character, distinct from the gold opponent marker. The Flight and managed Unity layout runs used the same 48 packets at 800 × 520, 960 × 600, 1280 × 720 and 1920 × 1080. Both show 112 requested markers, none in the other 80 views. The tip had to land within 9 px of the head or feet, with all four bands intact. These are behavioural checks, not a claim of identical camera matrices or native pixels. Uncontested watch views do not require a character label.

## Replay

From the project root:

- `python -B Art/Shipyard/cutaway.py --check` compares the 21 ranges for each frontend against the full and gallery-free SCF/GLB meshes for all four designs.
- `python -B Tests/Gallery/compare.py` checks [OcclusionB](../Sextant/OcclusionB/sight.json) against [CutB](../Sextant/CutB/sight.json) and checks the four 1:1 crops.
- `python -B Tests/Release045/deck.py` checks the developer rebuild against [the repeated replay](../Sextant/TwinsB/sight.json), [managed placements](../Sextant/CutNativeB/draw.jsonl) and the original crew and lap packets. Six altered receipts must fail, including an occluded defender and a missing marker.
- `python -B Tests/Gallery/lifetime.py FreshTrial` requires a new output name. [NativeFullB](NativeFullB/full/verification.json): all 27 managed resource cases passed. The cutaway must be reversible and the stage, not the global model, owns its temporary meshes.

Flight uses WebGL. Native occlusion, cascades and GPU memory still require a licensed Unity run.
