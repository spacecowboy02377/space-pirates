# DeckShade — parent review only

**Keep the shipping resolve for now.** The trial grounds the visible heel on timber and gives rails a little depth. At normal walking scale the gain at port and on the upper hatch is hard to see; the coat obscures the other sole. The grille is the strongest change, but mostly because it already has raised bars. I would not pay for this everywhere on the strength of those frames. Nothing is integrated.

[Matched crops](review/comparison.png) · [raw results and hashes](review/result.json) · [parent-only hook](optics.diff) · [replay instructions](../../Tests/DeckShade/README.md). `review/*-before.png` and `*-after.png` are unmodified WebGL captures; white in `*-delta.png` is **16×** the removed display luma, not the actual shadow. The scope is captured separately where visible.

## Visual measurement

Flight High, 1280 × 720, Chrome 159 / ANGLE D3D11 / RTX 3080. Real Ocean with 39 local Stage-P resources. Recorded .NET views; independent temporal histories on a held scene, frame eight. Luma is 0.2126 R + 0.7152 G + 0.0722 B on 0–255 display bytes. These are **all visible floor pixels within 6 cm of either mesh sole box**, not cherry-picked changed pixels. Actor-hidden depth rejects the body. P95 is the 95th percentile of per-pixel losses, not a percentage.

| View | Floor pixels | Stock → trial mean | P95 loss | Whole-frame mean loss |
|---|---:|---:|---:|---:|
| Cabin grille | 180 | 71.43 → 66.08 | 11.93 | 0.382 |
| Cabin bare timber | 391 | 90.38 → 88.09 | 8.92 | 0.359 |
| Port | 380 | 80.50 → 79.62 | 5.00 | 0.089 |
| Near weather deck | 235 | 115.91 → 114.73 | 6.21 | 0.231 |
| Battle, 12 ships / 47 shots | — | identical PNGs | 0 | 0 |

- Outside the footprint (19–30 cm), mean timber dropped 0.003; port and deck did not change. The same annulus on the grille contains rungs, **not** bare floor. Cabin rail region: 108.83 → 107.51, p95 loss 9.21. Upper iris rim: 86.74 → 86.27, p95 loss 4.00.
- Five image pairs: **zero changes** at 1,552,724 sky samples (eye Z ≥ 10 km), 2,099,881 far samples (≥ 25 m, includes sky), or 218,346 bloom-eligible samples (peak ≥ 0.87). Temporal RGBA16F including depth, velocity, halo and repeated scope pixels matched exactly. One port pixel's red channel rose by one after ACES while its luma fell. No luma increased. This tests the live Canvas2D scope, not the HTML menu.
- p95 standard deviation of the added near-sole signal across eight jitter positions: 2.58 grille, 1.70 timber, 0.72 port, 1.16 deck. Opposed samples alone left dark dots at oblique seams. A two-neighbour lip test reduced changes above four luma units in the 8,100-pixel bare-board crop from 182 to 21. Some thin details still vary. Six moving cabin frames covered 1.067 m with active hold and shutter, no halo difference and no changes at 1,682,956 far samples.

## Measured cost

GPU elapsed **ms**, 16 AB/BA pairs per view and window; A/A uses the stock resolve on both chains. Raw nanoseconds and untrimmed draws are in `review/*-timing.json`. Frame = held scene, shadows, motion and Optics; resolve = 12 repeated presentations per query, normalized to one. Independent medians differ from paired medians. No network, UI, readback or forced finish in a sample.

| View | Frame p50 A → B | A/A paired frame Δ p50 | Resolve p50 A → B | Paired resolve Δ p50 |
|---|---:|---:|---:|---:|
| Cabin | 0.9994 → 0.8678 | −0.0092 | 0.0296 → 0.1047 | +0.0752 |
| Port | 0.5130 → 0.5361 | +0.0195 | 0.0377 → 0.0578 | +0.0202 |
| Deck | 1.8821 → 1.8831 | +0.1075 | 0.0232 → 0.0279 | +0.0047 |
| Battle | 1.4188 → 1.4203 | +0.3564 | 0.0238 → 0.0233 | −0.0003 |

Interpret the small negative delta as noise. Short shared-GPU timings, not a frame-rate claim or low-end/4K test. No added draw, attachment, pass, texture, uniform or animation update. Lean used one direct scene render, 62 draws, 183,519 triangles, no post passes or targets on both sides. Direct MSAA was not byte stable near Earth's limb: 69 differing channel bytes A/A versus 58 A/B, none in the centre strip. The shader never ran on Lean.

## Hook and safety

`Playtest/src/deck-shade.js` is unreferenced. `optics.diff` imports it and inserts `deckLight` only in the final resolve **before** adding halo and tone mapping, not in temporal history or glow extraction. `git apply --check --no-index Evidence/DeckShade/optics.diff` passed on the original; tests applied it only to a temporary copy. No stage or recovery edit. Assumes WebGL2, a full-size origin-zero resolve, `px` = inverse render size and temporal `.a` = current linear eye depth in metres. Two lip reads plus six opposed integer pairs use that same texture, with ~6/15 cm radii at 56° (2.5–14 px outer clamp). Attenuation is capped at 18% in linear light; fades 16–25 m and rejects unsupported gaps, screen edges, strong highlights and saturated glass. It cannot infer hidden feet or tell emissive materials from ordinary geometry perfectly.

Adapted optics checks saw opposite ±17.139 px velocities, occluder rejection, tracking cancellation, zero projection error, 2,811 changed temporal channels with shutter on vs off, and zero shutter on a stall. A trusted WebGL loss/restore regenerated the environment and resumed history, glow, and the contact contribution (GL error 0). The browser was private and offline. No running player, save, Unity, installation, build or shared project write.
