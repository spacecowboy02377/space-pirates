# Suncloth · sail emissive parity and lifetime controls

The GLB uses the painted sail as its emissive map. The native painted clone had a constant glow, even in dark threads. `Unity/Assets/Scripts/Art/FleetMesh.cs` now requests `_AlbedoAffectEmissive` on the glowing cloth clone only. No replacement textures, damage geometry or universal change to glowing metals.

`python -B Tests/SurfaceMatch/check.py --live` checks the installed HDRP 14 Lit expression using FXC and the GLB/SCF inputs. Twelve maps and twelve negative controls. `red.log` → `green.log`: 480/480 mismatches (peak 0.0173838219) → 0/480 (peak 9.649e-8; FXC comparison 0). `render.log` covers property checks. This is not an HDRP framebuffer capture.

## Allocation witness

`python -B Tests/Suncloth/cost.py "Evidence/Release044/Source/Build 04.4/Unity/Assets/Scripts/Art/FleetMesh.cs" Unity/Assets/Scripts/Art/FleetMesh.cs --samples 12` measured recorded allocations, **not** resident VRAM. Each mode started 12 .NET 8 processes. Results in bytes at this revision, before deck cutaway work:

| FleetMesh | default cold bytes (frequency) | fixed JIT cold bytes (frequency) |
|---|---|---|
| 04.4 | 145595504 (5), 145601696 (7) | 145601520 (12) |
| Suncloth | 145599088 (6), 145605280 (6) | 145605104 (12) |

Both warm probes were invariant: 5648784 and 25597192 bytes. The 6192-byte split already existed before the material fix. Only the cost subprocess disables tiered compilation; the game is unchanged. The five-sample exact-equality requirement stays enabled. The cold difference between versions includes the recording double. `Intact/full/verification.json` and `../Binnacle/CombinedA/full/verification.json`: all 26 lifetime cases passed, no unowned handles or changed inputs.

## Damage regression

Updated the recording doubles to exercise the new material property and current wreck witness. Loader, LodLoad and Heraldry passed. `sunclothA` first exposed an obsolete test double. `python -B Tests/FarTears/run.py --replay sunclothB --grid 480` checks 2,978 hits from 8,748 triggers; GLB and SCF had zero failures, median IoU 0.92116 / 0.74627, maximum anchor shift 0.19985. Borderline votes: 4 GLB / 10 SCF.

The old hit digest assumed square aim instead of the shipped radial cap. Rebuilding 04.4 (`Tests/Suncloth/legacy.py`) reproduced all 20 current payloads. Restoring square aim privately reproduced the historical stream. Both are pinned separately, not rebaselined as one: `FAR_TEARS_RUN=sunclothB python -B Tests/FarTears/test_placement.py` passed 4/4, as did `final` and `suncloth44`.
