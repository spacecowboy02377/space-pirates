# Riven Hull · what the split exposes

**The ships really break apart. What looks false up close is the flat black end left on each piece.** All four hulls have two physical joints and four closed faces. The isolated prototype keeps the exact original perimeter, folds it inward to a torn edge and exposes broken frames, knee braces and severed copper lines. There is still a back wall; neither a live hit nor a split becomes a tunnel through a ship.

[Before / after, 1:1](shape/proof/01-before-after.png) · [All 16 Flight faces](shape/proof/02-fleet.png) · [Live hits](shape/proof/03-live-hits.png) · [Managed mesh replay](shape/proof/04-managed.png) · [Breakup and range](shape/proof/05-distance.png) · [Paired patch](../../Tests/RivenHull/riven.patch) · [Handoff / reproduce](../../Tests/RivenHull/README.md)

![The Ghost stern and Shearwater’s separated hull, current versus prototype](shape/proof/01-before-after.png)

## What is in the current ships?

| Question | Finding |
|---|---|
| Inked damage? | **Yes as a visual mark, not as painted holes in the base texture.** A dark flattened sphere, orange bars and atlas quads sit against the wound. Open breaches vent; the inner seal stops the vent and leaves a broken-line fault with embers. The pressure-dependent open effect drew 48 quads in this setup; the sealed fault used nine. Flight's ring has nine bars, the C# ring eight. |
| Genuine separation? | **Yes.** Bow, Hull, Stern, Keel, Drive, ForeSail and AftSail move separately. You see sky *between* the pieces. Both clients add short-lived joint debris, not a new hull topology. The release bank expires by 4.4 s; the wreck lasts 30 s. The clients use different section rotations and split limits, left intact here. |
| Exposed ends? | **Yes, but closed and almost featureless.** Two longitudinal cuts at local z = ±7 m produce four iron caps 2 mm inside the joint planes. All 2,720 central rays hit those lids at 0.002 m. The loose plates already look damaged, but they leave the field early. The long members crossing the gaps are pre-existing geometry, not added ribs. |
| See-through hull damage? | **No.** The intact, venting and internally sealed shell had the same first hit, position/index buffers and material assignment. The simulation models a leak; it does not excise the shell. Actual visual perforation is confined to sail curtains (Flight fragment discard; managed removal of cloth triangles). Interior seals leave the exterior job. Exterior repair removes it. Loss clears live jobs; suffocation is not a split. |

The [archived Last Salvo](../LastSalvo/README.md) and its [damage plate](../LastSalvo/take-10-enbi0t0a/Damage.png) show the distinction: Ghost's rig and three big sections separate, with the hole still on the sail. The [FittedFleet split study](../FittedFleet/offline-jOcWIe/10-Near-split.png) is an art/animation reference, **not** a replacement runtime model. I loaded the actual `Shipyard/Web` hulls with runtime heraldry and the SCF2 `Fleet` batches. All 12 near iron position and index streams matched the corresponding `Art/FittedFleet/Near` donor streams directly. The existing near/far replay exercised all eight study assets. Neither generated art nor the [approved lock](../../Art/Locked/approved.json) was touched. 02, 05 and 10 use Broadside-v2; 24 uses Ghost-v3.

### Live contact check

One historical [Fairlead](../Fairlead/README.md) Helm → Hull storm-lance contact at the 65 m setup per design. Current managed `World.Act`/`Step` reproduced each 42-point hit to within 0.00001 m of the archived local coordinate despite `Guns.cs` differing since that archive. The controlled Flight shots reuse those coordinates at full pressure, without workers. Positive offset means the marker centre sits outside the first visible broadside surface, negative means partly buried. These are individual contacts, not an estimate for every weapon or angle.

| Design | First surface at hit | Offset | Open vs clean, px | Inner seal vs clean, px |
|---|---|---:|---:|---:|
| 02 Keelwing | Hull_brass | +0.164 m | 144,656 | 12,743 |
| 05 Silk Knife | Hull_inset | +0.432 m | 198,071 | 8,039 |
| 10 Shearwater | Hull_iron | −0.229 m | 194,690 | 2,793 |
| 24 Secondhand Ghost | Hull_shell | −0.036 m | 198,835 | 11,399 |

[See the four scars](shape/proof/03-live-hits.png). The plume carries the open-hit signal. The particularly small sealed mark on 10 is partly obscured by the strake. This is a secondary issue; moving hit anchors or deleting live panels would have a different repair, targeting and art risk. The prototype changes **zero RGB pixels** in all 12 live controls. [Recorded contacts](final/hits.json) · [baseline mesh survey](final/base-survey.json) · [candidate survey](final/trial-survey.json).

## Prototype and measured benefit

On a visible near-tier `Split` only, the two clients read the paired iron end rows from the current section mesh. They move only those non-shared cap vertices inward to z = joint − outward normal × 1.64 m, narrowing the backing to 61% around y = −1. They join the **original two-millimetre-recessed outline** to a broken inner lip and deep wall. The hanging ribs and diagonal braces seat on the actual wall, not an assumed ship width. Each face has two uneven copper feeds. No new particles, timers, materials on the donor, gameplay branches, collider, pivot, crest or shell cut. Each insert is a static, identity-local child of the matching section. The middle mesh contains both cuts. A missing/nonmatching cap fails closed.

**Depth:** 2,161 / 2,720 central first-hit samples (79.45%) now reach more than 0.85 m behind the joint, versus 0 before. All rays still terminate. The rest mainly strike the exposed structure. Test grid: 170 rays per face, in the component's current world pose. The visual depth comes from geometry, not a flat transparent decal. The mouth remains a local recess; the opposite side cannot be seen through it.

**Visibility:** absolute difference of at least 24 levels in any 8-bit RGB channel between matched 1440 × 810 frames. Counts are full-frame changed pixels including occlusion and post, **not** a subjective score, alpha coverage, or a count of unique newly visible triangles. Four end-camera values are shown as a min–max range; distance is eye to aim. All split captures below are at 7 s except the explicit release sample.

| Ship | Area of each forward / aft cap | Flight 16 m, four views | Managed replay 16 m | Flight 56 m | Flight 98 m |
|---|---:|---:|---:|---:|---:|
| 02 | 44.16 / 48.83 m² | 131,687–148,902 | 122,511–135,639 | 13,526 | 5,339 |
| 05 | 41.03 / 45.18 m² | 120,392–143,109 | 97,592–131,785 | 12,330 | 4,842 |
| 10 | 46.40 / 57.30 m² | 148,276–183,475 | 146,278–172,748 | 16,039 | 6,202 |
| 24 | 55.26 / 59.78 m² | 165,435–179,847 | 135,446–165,002 | 16,949 | 6,678 |

At 1.8 s, with the same 288 loose-plate quads in each pair, 6,604–8,505 pixels change. At the shallow stern angle, 61,018–84,310 change. At 98 m the broad break still reads, but individual rib tips become hard to resolve. The original long rails, keel or drive can hide some structure, especially on 05. The design deliberately adds nothing outside the old edge to compensate. [Raw Flight control](shape/base-web/) · [prototype](shape/trial-web/) · [motion](shape/trial-motion/) · [all thresholds, camera and checksums](shape/metrics.json).

### Cost per visible near wreck

| Ship | Original Flight triangles | Added triangles | Increase | Added Flight geometry | Added managed geometry |
|---|---:|---:|---:|---:|---:|
| 02 | 151,352 | 2,864 | 1.89% | 378,284 B | 1,281,320 B |
| 05 | 136,286 | 2,832 | 2.08% | 411,576 B | 1,429,152 B |
| 10 | 163,032 | 2,960 | 1.82% | 464,168 B | 1,662,008 B |
| 24 | 172,054 | 3,088 | 1.79% | 394,972 B | 1,305,604 B |

- **Three** new mesh submissions per uncropped colour pass in Flight; three C# `MeshRenderer`s, each with one submesh, under Bow/Hull/Stern. No new shadow casters. At the close angles frustum culling reduced the measured Flight increase to **1–3** calls. The held 56 m frame adds three. Advancing the split one real 30 Hz step with motion vectors adds **six** calls total, double the listed extra triangles. These are draw counters, not timed GPU results or measured Unity calls. [Motion control](shape/base-motion/render.json) · [Motion trial](shape/trial-motion/render.json).
- Geometry bytes are raw working vertex/index payloads per wreck, not process/GPU allocation readings. Flight owns only the replacement positions of each iron batch and borrows the remaining buffers. C# instantiates three full readable meshes, which dominates its cost. Both add three insert meshes, one shared-per-wreck unlit material and one 16 × 1 linear RGBA lookup (64 B extra). Transient construction lists, driver and object overhead are excluded. The palette deliberately keeps bevels legible on the unlit side. It is stylized and does not simulate dynamic cooling.

### Registration, outline and lifetime

- [Registration data](final/registration.json): all 288 independent brace/feed roots intersect the actual web triangles. The 23,488 generated positions across both implementations match within **0.011 mm** after X reflection; UVs within 0.0000061; winding matches after reversal. No degenerate triangles. Every insert vertex tested against the original profile, with 21,784 off-rim samples also checked against the actual 3D side panels. The donors, every non-cap iron position, all seven pivots, order results and serialized world are unchanged.
- [Silhouette check](shape/masks/render.json): nine orthographic directions × three isolated iron + shell sections × four designs at 20 mm/px. **0 gained and 0 lost pixels** across 31,793,730 occupied samples. Before restoring the original 2 mm rim inset the test caught [seven edge pixels](shape/02e-silhouette.log). This check is separate from the coloured HDR frames; it does not claim every possible viewing angle was sampled.
- [Managed recorder](final/trial-managed.json) and [Flight lifetime](final/04b-registration.log): eight private assets per active wreck, stable on a held frame, released on hidden, near→far, expiry, revival/change of mode and destruction. Tested 290→291→226→225 m hysteresis, including reattachment and direct disposal. Five attachment cycles per hull; **160/160** owned assets retired per implementation, no double-release or shared donor destruction. Far LOD keeps the existing flat caps. Changing tier can reveal this detail step. No allocation for a clean vessel, live wound, suffocation, or the unsplit release instant.
- [Managed checks](final/04-managed.log): C# 9 API compile, warnings as errors, 65 files. Aftermath: 1,512 motion checks and 180 cut checks; normal, marathon, swap, root-first and reset native-handle simulations clean. [Flight / LeanScene](final/05-pivots.log): 16 tests passed. [SceneShift](final/06-tiers.log): 232 poses, 80 actual swaps, 1,368 wake checks. [FittedFleet replay](final/07-fit.log): 18,816 poses over both tiers.

## What the proof does and does not establish

One disposable offline Chrome, one tab, real Flight `Shipyard`, `Vessel`, heraldry, `Debris`, `BreachFX`, `Wreckage`, `Orrery` and HDR `Optics` at fixed states. No live session. One hundred and forty-four paired source frames (72 before/after pairs) plus four compositor witnesses; the latter match the corresponding canvas RGB exactly. Each shot resets temporal history and takes two samples. The early comparison includes deterministic Wreckage but not the random flash. The [managed control](shape/base-pose/) and [managed candidate](shape/trial-pose/) use the seven recorded local poses from the C# recorder. The candidate also imports the real managed insert XYZ, UV and index arrays. **These are WebGL replays with the Flight shell, camera and lighting, not native Unity screenshots.** They verify geometric registration and visibility under common optics, not native HDRP colour, native draw calls or performance. Native review, if later authorized, remains the visual sign-off. No Unity, paid tool, art generation, live player or timed benchmark was used.

The [initial Flight](shape/01-flat-web.log) and [managed](shape/02-flat-managed.log) failures predate the implementation. The recess-only pilot then [failed the rib test](shape/02b-lips-web.log) [on both clients](shape/02c-lips-managed.log); a [fit test](shape/02d-mounts.log) caught floating ends and duplicated buffers before the final seats. Intermediate studies are under `shape/lips`, `shape/ribs`, `shape/seated`, `shape/inset` and `audit`; **use `final/trial` and the linked patch only.** The fresh `final` run applied the patch only in its private copy, reproduced both baseline failures, and passed all checks against [167 pinned inputs](final/inputs.json). Six unrelated source files changed between the original pilot and that run, listed in [metrics](shape/metrics.json). Cross-checks matched the four candidate sources modulo Git line endings, exact managed streams, pose, contacts, mesh survey and attachment results. All 26 files in the approved art lock verified. Shared client sources remain unpatched.

A [second clean application and regression run](handoff/) after concurrent `flight.js` and `CanvasHud.cs` edits passed as well. The two applications have identical four-file candidates, baseline and trial surveys, contact data, managed mesh streams and registration reports. The interactive capture harness kept its Windows input handle after Chrome closed; the idle wrapper was stopped and the interactive path now releases stdin. A final offline bundle check verified both variants without another browser.
