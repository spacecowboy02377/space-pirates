# Footing · where the people actually stand

**Verified on private copies only.** The [Insurrection grating problem](../Insurrection/report.md) exists in the body coordinates, independently of the text. Pip and Vale both stood at `(0,0)` on the same floor. After the [two-file candidate](../../Tests/Footing/candidate.patch) they stand 1.84 m apart. The takeover, recovery and suppression still resolve. Nothing was applied to the game or either client.

[Replay instructions](../../Tests/Footing/README.md) · [baseline](baseline-Footing.log) · [candidate](candidate-Footing.log) · [machine-readable counts](summary.json) · [mesh witnesses](contacts.json) · [actor dimensions](models.json)

## Results

Both runs used fresh in-memory worlds and normal commands. Each produced the same outcome and text twice. A pair is counted once per checkpoint, **not** once per unique person. `Coincident` means centres less than 1 mm apart; `crowded` means less than 0.90 m, a conservative core clearance test. The forced-overload case is reported separately, not silently counted as a clear hatch.

| Same-floor check | Coincident pairs, original → candidate | Candidate minimum |
| --- | ---: | ---: |
| Pip and Vale | 1 → 0 | 1.8400 m |
| 12 below, including the captain | 66 → 0 | 0.9200 m |
| 11 after medbay, captain back at helm | 55 → 0 | 0.9200 m |
| 12 vs 12 on the weather deck | 132 → 0 | 0.9200 m |
| Same landing, defender already at grapple | 133 → 0 | 0.9200 m |
| Two crews at the market | 276 → 0 | 0.9200 m |
| 12 stopped at the bow | 66 → 0 | 0.9200 m |
| 12 during deployment | 46 → 0 | 0.9200 m |
| **136 ordinary checkpoints** | **8,178 → 0** | **0.9200 m** |
| **Extra: 24 deliberately occupying one E hatch** | **276 → 0** | **0.5250 m** |

133 of 136 ordinary checkpoints initially had someone under 0.90 m (8,179 pair-samples), versus none on the candidate. For every boarding size 2–12, real strikes, damage, cooldown, impact position, deck barriers, withdrawal and reboarding were checked. Three E round trips per hull, all 12 post exits, suit loss, 3 vendor interactions, both arrival orders and the initial join packet are covered. The 12-session test compares guest coordinates after a host update, not network latency.

**Motion is not collision-blocked.** The guarded party's first 8 straight steps went from 528 coincident pair-ticks to none, still advancing 0.20 m per tick. Across all movement samples: 7,363 coincident / 9,252 under 0.90 m over 1,830 ticks → 316 / 1,727 over 1,841 ticks. The start points differ, so path lengths differ. Of the 316 residual coincidences, 300 occurred while holding forward against the narrowing bow, 12 during forced hatch convergence, 4 on individual walks. Releasing at the bow cleared all 12. Individual paths compare the mover only; group walks compare the whole moving group. Pair-ticks are not a count of collisions or a probability.

## Why and what changed

- [Fleet.cs](baseline/Simulation/Fleet.cs) `Add` and both recruit paths begin with zero X/Z. [Navigation.cs](baseline/Simulation/Navigation.cs) `Station` defaults open rooms to zero, away hands to `(0,4)`; `Walk` clamps to the hull but ignores neighbours. [Prize.cs](baseline/Simulation/Prize.cs) does the same at the grapple, return and revival. [WalkUp.cs](baseline/Simulation/WalkUp.cs) has a fixed exit per station.
- Only [private Fleet](candidate/Simulation/Fleet.cs) and [private Navigation](candidate/Simulation/Navigation.cs) differ. A nonserialized last-footing marker distinguishes an incumbent from an arrival. Reserve enlistments before the first packet, settle idle humans after a step, and reserve a new floor before a same-tick steering order. Preserve the immediate board anchor expected by [the combat suite](harness/Tests/BoardBalance/Match.cs). Diverging walkers remain free to separate on their own.
- Prefer planted occupants, fixed posts and installers. Search bounded staggered positions on the occupied hull and layer, except one shared market. Use the existing deck taper and recheck `Nearby` type and slot before accepting. Do not alter `Walk`, speed, damage, timers, `Strike`, inventory, vendor logic, UI, protocols, saves or AI. Where no valid spot exists the actor stays put. The special tight hatch fallback is **not** general crowd physics.

## Physical evidence, not nameplate inference

[measure.py](../../Tests/Footing/measure.py) read all three ranks' GLB and HBR1 index/vertex buffers and verified they match. Joint runs from `Playtest/src/PoseRig.js` exclude cuffs, gloves, held items (8, 9, 11, 12); boots, torso, head, coat, sash, shoulders and upper sleeves remain. The largest static core radius is 0.428051 m, compared with 0.510 m including cuffs and 1.311 m including equipment. The 0.90 m test is conservative for those upright **cores**, not blades or animation. Position conventions: `Playtest/src/stage.js` 122–134 mirrors X; `Unity/Assets/Scripts/Client/OrbitalStage.cs` 108–125 does not. Boarders face the other way. Cabin/gun, weather deck/helm/lookout/boarding, keel, and market are separate planes. Downed/exiled people are not counted.

[contact.py](../../Tests/Footing/contact.py) cuts the actual indexed triangles every 5 cm starting at 2.5 cm. A strict crossing at the same height or an identical overlaid mesh proves contact; disjoint radial bounds prove separation. No sampled crossing alone is **not** proof of separation. The 10 traced poses use snapshot ranks and stage yaw, not animation or smoothed client transforms. The original 12-vs-12 landing has 132 confirmed core overlaps in each convention, the candidate none.

**Hard limit:** all 24 standing inside the 1.70 m E radius cannot retain 0.90 m clearance: disjoint 0.45 m discs would require `4.86π m²` inside `4.6225π m²`. The candidate keeps E usable for everyone, including a successful transition below, with no identical centres or displaced defenders. Still, 29 pairs are under 0.90 m. Each convention has 3 confirmed core contacts, 22 unresolved, 251 separated by bounds. Do not interpret this as an overlap-free 24-person hatch.

## Gameplay checks and remaining risks

- [StationRace](candidate-StationRace.log): 12/12 and 42,353 checks, including 12 simultaneous station occupants, all post handoffs and late repair contention. Both variants use the same [frozen rules](sources.json) and [frozen test inputs](harness.json). The snapshot was refreshed together with the other owners’ station confirmation changes; no race test or production source was edited.
- [Reach](candidate-Reach.log): 48 opposite-corner lanes, 152 impact cases, 459 repair sites and a maximum service gap of 1.0991 m. Direct drive case unchanged: 40 ticks to dispatch at 0.9469 m, 90 installation ticks and 450 robot ticks; restored at frame 596. A second human could not displace the installer or steal the claim.
- [BoardBalance](candidate-BoardBalance.log): 31/31, including blade/pistol reach and helm, pressure and watch outcomes. [Simulation](candidate-Simulation.log): 31 scenarios. [Trials](candidate-Trials.log): 108,000 ticks. Outputs match the unpatched snapshot except elapsed wall time.
- **Position matters even with unchanged range rules.** At 12 vs 12, 94/144 opposing pairs were inside 4.8 m after settling, formerly 144/144. Every boarder retained a blade target at every tested count, as did every defender at 12 vs 12. A selected distant target may require closing. The largest correction on the guarded release was 1.9646 m, not an all-case bound; corrections are discrete and should be reviewed for feel. Same-frame orders can observe the old shared anchor before the next step. No render, animation, save, transport, production build or live service was exercised.
