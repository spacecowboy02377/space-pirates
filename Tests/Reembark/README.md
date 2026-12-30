# Reembark · isolated Flight lifecycle regression

[Results and interpretation](../../Evidence/Reembark/report.md) · [machine-readable checks](../../Evidence/Reembark/verification.json) · [candidate, not applied](release-on-leave.diff)

From `D:/space pirates` with the existing local Stage-L build, `Playtest/node_modules`, Chrome, Git, Node and .NET SDK 8. Tested: Node 20.11.0, .NET SDK 8.0.408, playwright-core 1.55.0, Three 0.174.0, esbuild 0.25.10. No install or download. Chrome defaults to `C:/Program Files/Google/Chrome/Application/chrome.exe`; `GAME_BROWSER` can name a compatible local binary. Do **not** run different browser jobs concurrently.

## Recheck saved captures (offline; no launches)

```sh
node Tests/Reembark/verify.mjs
node Tests/Reembark/check.mjs sustained
node Tests/Reembark/check.mjs proposal --clean-menu
node Tests/Reembark/check.mjs fx-proposal --clean-menu
git apply --check --whitespace=error Evidence/Reembark/working-context.diff
```

`verify.mjs` checks the fixture and probe hashes, materializes the original, intermediate and final bundles in temporary owned scratch, revalidates all runs and both negative controls, then checks the saved digest. It never applies to the game. The final dry-run Git command is an optional compatibility check against the current working sources; those may have moved since Stage-L. `--save` on the verifier is a one-time exclusive create, not an overwrite.

## Make fresh captures

Use unused labels. Each command creates its own directory under `Evidence/Reembark`; existing paths are refused. Each run launches and closes a single offline browser/tab and deletes its temporary build and profile. The numeric argument is whole rounds (5–20 for verification), not match count. The first two rounds warm all routes. Default routes per round: solo market, private host cabin, private officer market, same-world officer resume/host shutdown, solo mining, solo combat and rescue. `--fx` adds a private grapnel case and weak buffer checks. No waits are accelerated: stock allows all pending 18-second launch deadlines to expire; every variant also tests a genuinely unanswered join.

```sh
node Tests/Reembark/run.mjs sample-stock 10 stock --heap
node Tests/Reembark/run.mjs sample-final 10 proposal --heap
node Tests/Reembark/run.mjs sample-long 20 stock --heap
node Tests/Reembark/run.mjs sample-fx-stock 6 stock --fx
node Tests/Reembark/run.mjs sample-fx-lists 6 lists-only --fx
node Tests/Reembark/run.mjs sample-fx-final 6 proposal --fx
node Tests/Reembark/gl-control.mjs sample-driver
node Tests/Reembark/check.mjs sample-stock
node Tests/Reembark/check.mjs sample-final --clean-menu
node Tests/Reembark/check.mjs sample-fx-final --clean-menu
```

Expected negative controls: `check.mjs sample-stock --clean-menu` rejects retained scenes and stale launch timers. `check.mjs sample-fx-lists --clean-menu` rejects leftover breach buffers. `lists-only` omits only the renderer binding reset from the proposed patch. Captures made during development in `lists-only/` and `fx-lists-only/` retain their original `variant: proposal` metadata; `verify.mjs` identifies them by recomputing the exact intermediate input bundle hash, not by that old label.

## Boundaries and evidence

- `Tape.cs` links the staged DLL offline (local-only project restore; no game server). Stage-L `GameSession`, `Instruments`, `Codec`, `Ledger`, private peer send/receive and world ticks supply actual view data. Hits and a boardable encounter are deterministic fixtures. No `Direct`, external sockets, user files, save slots or real voice. `views.tsv.gz` holds round, world serial, route, step, serialized view. A resume reuses one serial on purpose.
- `run.mjs` checks the DLL and staged JS by SHA-256 and checks every requested asset against `flight-build.json`. A Playwright route supplies only those local files on an offline virtual origin. The only bundle hooks replace the WebSocket with in-page delivery and expose the existing Ocean/Foley instances. The harness checks launch, press, move and stop against simulated Flight UI output. It does not test the transport implementation. The warm run never reloads the page. At the end it explicitly reloads that same tab, checks the callsign and fresh renderer, then cancels one join and lets another time out.
- `probe.mjs` observes native rAF/timers, `renderer.info`, `renderBufferDirect`, actual GL creation/deletion and `is*` tests. Weak references are taken immediately before leaving, checked after two CDP collections at menu and next launch and culled when dead. Samples in `result.json` include entry, active (last in-game view), and menu for each run. `beforeIdle` and `idle` bracket real deadline drain. `attributes.mjs` adds weak references for specific geometry, maps and array backing stores. Only after that run and its idle sample does it call renderer `resetState()` as a separate control.
- `heap.mjs` reduces CDP snapshots to census and incoming-edge counts, not raw heap dumps. Snapshots vary by run length and were expanded for the sustained test; consult each `heap.json` label list. Browser-only `gl-control.mjs` tests actual linked and deleted program handles with and without the parallel compile extension.
- `proposal.mjs` uses the compressed frozen source inputs in `Evidence/Reembark/stage-src.json.gz`. It refuses any reconstruction not byte-identical to Stage-L before applying the patch only to disposable copies. Browser hooks are identical for the stock and candidate. The final diff is the only proposed product change. No rebuild of shared staging is needed.
- `check.mjs` asserts fresh world IDs, replay order, role/room, crew reconnect, loss/relaunch, effect submissions, weak generation release, callback/listener budgets and exact warmed visual counts per route and phase. JS and backing-size limits are coarse review alarms, not the basis of the retention verdict. `verify.mjs` is specific to the saved evidence set, including the observed browser cache behavior. Use `check.mjs NEW_LABEL` for new runs.
