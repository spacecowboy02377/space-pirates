# Salvage Ledger — player-facing save recovery

From `D:/space pirates`, on Windows with the existing Stage-L build, Node 20, Playtest's `playwright-core`, local Chrome (`GAME_BROWSER` overrides its path) and Windows PowerShell:

```console
node Playtest/qa/salvage-ledger.mjs
node Tests/SalvageLedger/cold-reload.mjs
node Tests/SalvageLedger/backup-visibility.mjs
node Playtest/qa/salvage-ledger.mjs --strict-ux
```

Run one at a time. The ordinary run fails on a missing required notice, wrong economy or location, failed controls, lost protection, browser errors or a broken return to play. `--strict-ux` additionally fails on the observed player guidance issues **after** collecting the evidence. No servers, downloads, builds or installs to set up. Allow several minutes on SwiftShader.

The runner takes no save directory, stage, URL or PID. It checks the Stage-L web manifest, refuses an occupied `127.0.0.1:39469`, waits for its own apphost's banner and reuses only that address. Each invocation owns a fresh `Tests/SalvageLedger/work-*/saves` and Chrome profile. It kills only its spawned Stage-L processes and releases its own file reader. Normal and assertion-failure cleanup delete that work directory. Fresh per-run `Evidence/SalvageLedger/run-*/trace.json` and numbered JPEGs record the actual labels, hardware backend, stage hashes, host lifecycle, observed ledger fields and findings. No save files are needed as inputs or kept in the evidence.

## What is under test

- Actual solo `Set sail`, Trade, vendor buttons, chart controls, HUD, Options, disconnection card and a second tab in the **same browser profile**. No game API calls, injected commands, fabricated packets, patched bundles, source-only DOM replicas, clock overrides or edited money. Chrome is headless with CPU SwiftShader; Lean and Sound off are selected on the real menu. Audio output is disabled and the browser blocks nonlocal game requests. No private-match mode or microphone access.
- Start on non-default 05 in Free sail. Dock (`O`), enter market (`G`), walk (`W`) to the armourer, fit a suit, move right (`D`) and sign Iron run. Cast off, mine (`N`, `Enter`, `M`) until Trade says *dock to collect*. Abruptly terminate the **local game process**, not just the tab. Check the still-open UI, restart the same private host, and use Reload flight deck. Check restored credits, suit, contract state, empty hold and target range. Continue through real player actions, not just a decoded ledger.
- With 05 still occupied, try it from the second tab, play another hull, then retry 05 after the first captain leaves. Verify that changing a callsign is not a new save.
- A temporary local reader grants `FileShare.Read` but not delete sharing on the generated primary. A second suit purchase therefore encounters a real failed replacement while reads remain possible. Observe the failure and Options after the toast expires. Compare crash/restart with unblocking and using Trade again while still docked. Verify the successful retry survives a new launch.
- With the host stopped, truncate the run's primary to force the genuine older backup. Verify its visible notice and earlier wallet/gear. Mine and settle that recovered contract and launch again in Raid. With the host stopped again, truncate both records, verify refusal, dock a different ship and verify neither damaged file was replaced. This is deterministic fault injection, not a claim that the ordinary host crash corrupts a save.

`Free sail` controls raiders. An empty design and one with progress are both launched through the actual form; this suite does **not** force a protocol-only `fresh` flag. `Tests/StartFresh` and `Tests/BridgeFix` address lower-level behavior. This trial covers the Windows Flight player on a fixed port, not Unity, live saves, or the normal launcher's port selection.

## Short companions

`cold-reload.mjs` repeats the failed purchase in its own new save and uses **Leave voyage**, not a kill, with the read lock still active. It then follows the recovery button **before** the killed local host has been restarted. It checks what happens to the instructions, restarts just the trial host, reloads the old address and tests a real dock on the previous bank. The browser's native connection refusal on the test address is intentional in this diagnostic. Both scripts support `--strict-ux`.

`backup-visibility.mjs` earns two suit tiers and truncates the generated primary twice. It compares the first load on a cold page to the same recovery after another hull has already launched and returned to the menu. Each pass samples the Chrome compositor over the toast transition and records when the visible HUD label actually changes. The timeline and frames distinguish a live DOM label from what someone could have seen behind a slow loading screen.

## Reading the evidence

The full run observes the actual HUD toast element before Set sail and captures Chrome compositor frames around its first display (`22-backup-frame-*.jpg`). This matters on SwiftShader: by the time a post-launch screenshot command returns the short-lived message may have expired. `trace.json` records display bounds checks and mutation times separately from screenshots. Times describe this run, not a guaranteed reading window.

Optional, with local Pillow: `python -B Tests/SalvageLedger/sheet.py run-XXXXXX` (replace `run-XXXXXX` with the **full** trial’s folder name). This creates `hud-comparison.png` in that run, using unscaled crops from the matching full frames. The ordinary UI suites do not need Python.
