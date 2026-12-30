# 26 · Unity resource lifetime audit

**No ownership leak in ordinary combat or re-entry.** `python -B Tests/NativeLifetime/run.py` passed all 17 paired cases (34 ledgers). Both snapshots compiled against local Unity/HDRP managed references. The candidate changed no healthy-path counts, peaks, cache sizes or activity. Production was not edited.

| Original, healthy paths | Observed after deferred destruction |
|---|---|
| Shipyard: 48 instances, four designs × both tiers | All near counts match `Art/Shipyard/catalog.json`. Twins have independent roots but share 175 near + 65 far meshes, 22 painted materials and 22 maps. |
| 48 voyages, 144 controlled fights, 12 same-frame restarts | 852,547 modeled objects created, 852,103 retired. **444 identical cache handles** across all exits: 267 meshes, 154 materials (130 Finish), 23 textures. 57 borrowed handles excluded. |
| Same run: 1,728 tier switches, 576 culls/returns | All 13,632 wind copies, 5,520 private tears, 8,136 wake meshes, 144 rank meshes and 576 skinned renderers retired. Sails use MeshFilters; crew use 16-bone skins. 2,880 parked copies reused. GC retained 0/60 stage and 0/1,356 property-block weak targets. |
| One 32-fight voyage; four unedited solo raids | All 31 between-fight samples held at 1,579 owned handles. Real `Flight.Update` advanced 7,200 raid ticks, 82 distinct damage signals. Zero unowned on exit. |

## Conditional failures, not observed in normal play

Counts are lost ownership **per induced failure**, including scene nodes/components. First ten cases ran three times each then retried successfully; original residue persisted. **Candidate: zero in every row.**

| Trigger | Original residue | Fix exercised on private copies |
|---|---:|---|
| `FleetMesh.cs:75–83,110–116,150` Keelwing SCF2 tail, near / live far switch; rejected PNG | 52 / 27 / 1 | Roll back 46/19 meshes plus 3/4 paint-map pairs, or the failed texture. Never destroy borrowed Finish. |
| `CombatArt.cs:26–33` rejected HCR1 crest | 200 scene handles | Destroy unattached vessel and failed craft group. |
| `OrbitalStage.cs:32–46` missing Market | 140 scene + 46 assets | Dispose berth and kit when the constructor aborts before `Flight.Show` publishes it. |
| Forced HDRP validation throws: `IonWake` / `Berth` / `Finish` / `Livery` / `Lodes` | 2 / 33 / 4 / 7 / 5 | Roll back private allocations; parent crew before fitting; create ore root after materials validate. |
| `OrbitalStage.cs:83` synthetic same-ID replacement, missing 05 | 310 scene + 46 assets | Build first; otherwise retry and teardown both touch the retired craft (`CombatArt.cs:63`). |
| Hierarchy destroyed before `Flight.OnDestroy` | 54 meshes + 11 materials + 7 textures | `InterceptField.Reset:216` first touches a dead renderer. Skip scene-only resets on dead root; still release skin, wake, wind and torn assets without writing dead filters. |
| Registration hooks, no automatic unload | 105 → 205 → 305 cumulative | Release generated Finish, Harbor and StallSigns objects and reset dependent FleetMesh together **only after all users exit**. 31 Finish materials still reachable via FleetMesh were not orphans. |

These are managed call-recording results, not GPU bytes or proof of Unity unload order. GC cannot discharge the explicit handle ledger. Faults were injected in memory, not found in shipped art. See [harness boundaries](../../Tests/NativeLifetime/README.md), [verification](verification.json), [review diff](candidate.diff), [hashes](inputs.json) and paired JSON site/stack records.
