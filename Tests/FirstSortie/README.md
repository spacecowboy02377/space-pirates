# FirstSortie · real Flight UI, local only

[Observed findings](../../Evidence/FirstSortie/report.md) · [Side by side](../../Evidence/FirstSortie/comparison.png) · [Proposed unified diff](FirstSortie.patch)

The diff is **not applied** to shared source. It changes only the mentor and Guide text in `Unity/Assets/Scripts/Session/{FirstWatch,Panels}.cs` and how `Playtest/src/hud.js` describes Enter while a panel owns it. No input interception, trade rule, mine rule, balance or save changes. The intended landing point is current source, **not** the numbered release. Keep the default opening dock lesson and panel ownership of Enter/Space. `r.targetChoice` is needed for N/Chart selections; the last plotted lock also covers Enter on the automatically selected starting rock without N.

From the project root, run **one at a time**, using the installed Windows Python with psutil, pywin32 and Pillow, Playtest's existing Node dependencies and installed Chromium. Private source builds additionally use the local .NET 8 SDK, cleared package sources and the `patch` utility for a candidate. No installs. Never run `sail.mjs` or `bundle.mjs` independently.

```text
python -B Tests/FirstSortie/rehearse.py release free
python -B Tests/FirstSortie/rehearse.py release iron
python -B Tests/FirstSortie/rehearse.py release detour
```

Replace `release` with `current` for unmodified source or `candidate` for the same procedure with the patch applied **only to a private clone**, with zero context fuzz. `free` takes the F1 route and intentionally tries an early cut and a cancellation. `iron` signs the contract, tests focused Chart Enter and buys hull plating. `detour` follows P before mining on the auto-lock, then recovers via N, Enter and M. Each route starts fresh and checks the upgrade after leaving and re-entering the same design via the menu.

`rehearse.py` extracts only `SolarCutthroats.exe` and `Flight/` from `Builds/Milestones/Flight-04-3.zip`. It never starts the installed game. Current and candidate use their own new offline host and fresh JS bundle on the ZIP's static art. The script reuses the Windows job, exclusive bind, listener ownership and isolated environment helpers from `Tests/PortProof/owned.py`, setting address and origin **in this interpreter only**. It will fail on an occupied port. It checks the exact owned executable, address, arguments, bank and served HTML/JS/CSS before a new browser context can visit `http://127.0.0.1:39783/`. No private match, direct control requests, time manipulation, saved-game editing or state injection. The browser uses only visible controls; outbound command names are recorded passively. Private app, saves, temporary home and browser profile are removed on exit. The job closes only its children. `playerExit: 1` with `stoppedByHarness: true` means deliberate teardown of the pinned test server, **not** an application crash.

The first printed path names a unique directory in `Evidence/FirstSortie`. Run `python -B Tests/FirstSortie/check.py RUN_NAME [RUN_NAME ...]` against the **directory names**, not entire paths. It checks player UI, receipts, upgrade persistence, image decodes, isolation and tutorial cues. On an original build it should go red on guidance only; `--baseline` instead requires all the original prompt failures. A patched run should pass without that switch. The evidence is checked independently of the playthrough so a misleading cue never aborts a run before the sale. `python -B Tests/FirstSortie/compare.py --check` verifies the stored illustration against the reviewed captures and does not start any game.
