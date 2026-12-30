# Mooring — an offline player/command comparison

From the project root in Git Bash:

```bash
python -B Tests/Mooring/run.py                 # newest staged DLL by mtime, with Flight manifest
python -B Tests/Mooring/run.py --stage Stage-P # pin a stage instead
python -B Tests/Mooring/run.py --source        # current unmodified code, copied first
python -B Tests/Mooring/run.py --candidate     # preview.patch applied to temporary copies only
for suite in Berth TradeAudit ShopActions FirstWatch; do
  python -B Tests/Mooring/run.py --candidate --suite "$suite" || break
done
node Tests/Mooring/verify.mjs                  # optional argument: Stage-P
```

`run.py` exits **2** after writing a completed run with findings (expected on the original); **0** means clean. A build, manifest, changed-input or invariant failure aborts instead of certifying that run. Rerun affected checks after concurrent edits. `verify.mjs` compares saved cases against their input hashes and writes `Evidence/Mooring/comparison.json` only when the stage and source agree on the spatial observations, the candidate is clean and all four adjacent checks passed against that patch. Unrelated weapon readiness copy drift is reported separately. Pinning a stage does not pin the source checkout. Preview hunks intentionally fail closed on incompatible changes.

Needs already installed .NET 8 SDK, Python, Node (tested with 20), Git for the private preview, `Playtest/node_modules/three` for source checks, local Unity managed assemblies (`UNITY_MANAGED` can override the path) and existing `Tests/UnityCompile/References/HDRP/bin/Release/netstandard2.1` references. No package feeds. Temporary files, CLI home and `--artifacts-path` are under `Evidence/Mooring/offline-*`, removed on exit. No launch of a player, server, browser, Unity Editor or save slot. The patch uses a **temporary layout**, e.g. `hud.mjs` is a copy of `Playtest/src/hud.js`; it is not for applying at repo root.

## What is measured

- `Deck.cs` exercises the staged host DLL's `Bridge.Dispatch` and `Frame` through an in-memory byte sink, no connection. Each attempted dock and boundary sale also runs on a branched pre-action snapshot via `World.Act`. `inspect.mjs` executes the manifest-checked Flight bundle up to, but not including, application startup. It measures real Three vertices in world coordinates, gate facing and lamp state, then records `Readout.paint` on a minimal DOM. The comparison uses current managed `Client/Berth.cs` CPU `Gate` and `Read` in both modes. This is not a native Unity render, WebGL screenshot, CSS/occlusion test, guest-acknowledgement test or reward wording audit.
- `Trial.cs`: 02/05/10/24, six directions, exact **float** distances 99 and 100 m (the south-axis fixture corrects one ULP with a small tangential offset), with and without combat, 99.25 m, slant range, moving both ways, a hot moving arrival, off-helm, ore targeted instead of Anchorage, G before O, boarding, capture and the final combat tick. The same HUD sees the last denial and first eligible click. A prize captain is reappointed by a human and given an active home or follow order. Malformed cargo and near-limit balances are deliberately injected in memory, not claimed reachable through gameplay.
- `Market.cs`: at every merchant, E, menu rows and actual transaction at the authored edges and one centimetre on either side; real WASD to approach, step back, stand between booths and cross with Trade open. The old merchant key is replayed after crossing. G is tested separately from E.
- Existing tests are reused, not copied into the project: Berth managed + Three checks, a 13-case offline TradeAudit port/market whitelist (no persistence), ShopActions and FirstWatch. Run `--source --suite ShopActions` for the unchanged entrance contract.

## Reading the results

`Evidence/Mooring/<stage>.json`, `source.json` and `candidate.json` contain stable `hull/case` IDs, before/after control and state observations, ring statistics, SHA-256 input fingerprints and overlapping UX flags. `candidate-*.json` contain the pre-existing suites' actual outputs. A flag is a policy or clarity issue, not necessarily a gameplay permission error.

- On Stage-P the physical signal matched all 216 docking attempts. The unblocked gate is centered on 99 m; the light has thickness and decorative tails, not a different command radius. The Trade row was clickable on all 140 refusals; 120 also labelled Space as Dock. Combat could be visible in target detail but absent from the alarm. A 99.25 m approach rounded to 99 m. The previous denial lingered into the first clear frame in 12 transitions. The preview shares the block reason, distinguishes just-outside range, and expires only the local approach refusal, not a later unrelated refusal.
- `2/stall/0/x-1/0`: the intended inclusive outer edges at |x| = 4.2 or 9.8, z = 2 were missed on both side stalls due to float subtraction. No remote sale was authorized. Some stale keys only named a vendor. Guidance still told buyers already at a stall to walk forward, or sent them straight down a gap. The preview compares world-space bounds, names the required stall and explains lateral travel. **G returns to the entrance** by ShopActions contract; E opens Trade in place. The preview discloses that distinction rather than changing G.
- `2/prize/-1/cast-off`: manually fulfilling the home order could leave the helm under flagship control after departure. The preview retires only the fulfilled home order, retaining other orders.
- `2/hold/negative` debited 250 → 210 and `2/hold/sum-wrap` produced −2147483398 while showing serviced. Private policy: validate the whole split and contract headroom, preserve invalid cargo, contracts and wallets, still supply air/repairs, and show a service-only warning. Empty holds and valid large splits stay legal. This is a proposed guard, not a migration or repair of existing saves.
