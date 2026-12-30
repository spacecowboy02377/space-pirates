# Prize rules — isolated Release checks

Only `Unity/Assets/Scripts/Simulation/Prize.cs` changed in this workstream. Each `before-` / `after-` log contains the exact build and run commands, output and exit code. The `red-` logs capture intermediate failures while adding the new simulation-only checks. All artifacts used private paths under this folder, with SDK 8.0.408 and package feeds disabled.

| Check | Before | After |
| --- | ---: | ---: |
| TradeAudit: 10 boarding, port and plunder cases | 7/10 | 10/10 |
| Succession: full suite | 31/35 | 33/35 |
| PrizeAudit: full suite | 43/43 | 43/43 |
| Simulation: full suite | — | 31/31 |
| PrizeFix: simulation-only test groups | — | 5/5 |

- `victory-recrewed`: power 0.80 → 1.00, still zero claims and zero bounty cargo. Empty prizes grant no recovery. Re-capture transfers only actual cargo, never a second contract credit or bounty.
- Boarding spends launch grace only on success. Accept and execute each renew the 32 s port lock; an over-cap refusal and settlement replay do not. A wreck with boarders aboard is still salvage, not a prize.
- `World.Armed(Hand a,Hand b)` exposes weapon access. Filter candidates through `World.Opposed` for faction hostility, as `Strike` does. A deckhand on lookout can fire only at a boarder on the same deck of their own hull.
- `selected-deck` and `lookout-hud` still fail in this full Succession run; those require separate controller work. `hostile-resume` now passes following concurrent session changes, not a change to mutiny resolution here.

Prize.cs SHA-256: `5d564379d819d3125e5417b9295bc10460be00e9f1297c3a10837f5842d2c44a` → `997bcc74134fe8330901e50fea95e71417a430b4efcd5bf38402b6aa1058f80e`.
