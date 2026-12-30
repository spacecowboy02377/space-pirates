# Solo launch safety — offline Flight Test

Run from the game root with Python 3, a .NET 8-compatible SDK/runtime, Node 20.11+, the existing `Playtest/node_modules` (`playwright-core` and the three bundled font packages), and installed Chromium. `GAME_BROWSER` can point to a local Chromium executable; otherwise the runner looks for Chrome, Edge, then Playwright’s local browser. Nothing is installed or downloaded.

```console
python -B Tests/StartFresh/run.py
python -B Tests/StartFresh/run.py --strict-labels
python -B Tests/StartFresh/run.py --proposal --strict-labels
node --test Tests/StartFresh/labels.test.mjs
```

- The default tests current source. Broken behavior, a false receipt, an unexpected reset action or an unhandled page error fail the run. Missing explanations are grouped by type; `--strict-labels` also fails on these **after** all safety checks. `--capture` optionally saves menu/HUD crops in a new `Evidence/StartFresh/Review` subdirectory. No save files are retained.
- `--proposal` is a separate experiment, **not a game change**. `proposal.py` writes only two files under the run’s disposable `work-*` directory: the same Flight module with a different Solo hint, and the same Bridge with three `game.Warn` branches after the existing recovery case. This exercises the real notice path after `game.Begin`, not injected text, fabricated frames or a wallet heuristic. It deliberately stops if its source anchors change. Once the game wording changes, test the new source without this flag.
- `run.py` builds only this harness with local restore, no shared compilation, and isolated build, browser and save directories. `Program.cs` links the shared Simulation, Session (without Direct), and Flight Bridge. Commands go over stdin to `Bridge.Dispatch`; `Bridge.Frame` writes to a memory sink. The fixture compares the primary and backup payloads for all four private slots after each command. It accepts no save path. The temporary directory is removed on exit.
- `dom.mjs` runs the real HTML, CSS, `flight.js` and `hud.js` in offline Chromium with an allowlist of local resources. It substitutes the WebSocket transport, audio, renderer and portraits. `menu.mjs` clicks the real form and drives Chromium keys, focus, inert panels and a controlled browser clock. Deliberate repeated `requestSubmit` calls probe disabled paths; handler-only key events test pause guards separately from native Enter activating Resume. No host, real socket, microphone, GPU game rendering, simulation clock loop or Unity player is exercised.

## Contract

**Set sail** uses the selected hull’s last successful port save if there is one. Free sail changes encounters, not storage. Test all four designs in Raid and Free sail both empty and with distinct complete ledgers. Check preparation cancellation, a delayed first world after cancellation, pause/leave, repeat keys, a real competing 05 lease (ordinary and explicit request), retry and another design, and recovery of a missing 10 primary from its backup. A recovery notice must take priority. A success receipt is checked on the first painted HUD, never inferred from the wallet or an unpainted packet status.

There must be no destructive reset control. The fixture first proves the submitted form omits `fresh` or sends `false`; only the protocol tests opt into `fresh:true`. An undocked exit or rejected dock must preserve the bank. Only a successful dock (`O` or `P` then `Space`) may replace the chosen primary. Check its previous backup, every other design, and a normal relaunch: a banked 250-credit default ledger still counts as a **load**. This is not a crash, migration, full storage-fault or cross-process contention suite.
