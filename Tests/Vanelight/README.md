# Vanelight replay

Off-tree Flight wind/trim investigation. [Results](../../Evidence/Vanelight/report.md) · [visual comparison](../../Evidence/Vanelight/comparison.png). `candidate.patch` is a review artifact, **not installed**. The runner never applies it to the working tree.

## Run from the project root

Choose unused, lowercase labels. Leave the two delivered runs `current` and `candidate` intact.

```sh
python -B Tests/Vanelight/run.py stock-repeat --controls --proof
# Expected RED on the sampled stock inputs: missing-cue assertions, not a compiler or browser failure.
python -B Tests/Vanelight/run.py proposed-repeat --candidate --controls --proof
python -B Tests/Vanelight/verify.py stock-repeat proposed-repeat --label repeat-proof
```

Prerequisites already present here: Windows, Python with Pillow and Segoe UI (for the comparison only), .NET SDK 8, Node, Chrome under Program Files, Playtest's esbuild/playwright-core, and read-only scene assets under `Evidence/Builds/Stage-P/Flight`. No installs. A fresh run creates only `Evidence/Vanelight/<label>/` and a disposable private stage in that same parent. It refuses overlapping destination names, divergent patch context or source drift. No ports are opened: `127.0.0.1:39788` is an intercepted offline origin. Browser state is temporary, local storage writes disabled, sound replaced by a silent stub, services and sockets blocked. The C# bridge uses stdin/stdout, not live multiplayer. Do not run the project directly in place.

* `--candidate`: apply exact-context changes only inside the private source copy. Without it the current tree is tested as read.
* `--controls`: run the existing GunDirector and ArcSafety projects in the copy and capture their output. `--proof`: keep the real WebGL renderer and save PNGs. Without proof, only the 3D scene is stubbed for a faster HUD pass. `--survey-only` stops before the browser.
* `Probe.cs`: use the original FireCard sight exercise without invoking its exporter. Start deterministic GameSessions, launch a second ship, set orbital starts and headings, then drive both helms from rest through orders. Use real gun and lookout selections, Gunnery readouts, shots and ticks. Log the entire neutral/trimmed crossing grid. Only inputs, initial formation and clock are controlled. Contact means the simulated shot touched the rival, not a score estimate.
* `check.mjs` and `eyes.mjs`: load current Flight with local scene assets. Send browser keyboard events through Flight's handlers and step actual C# orders before painting the returned state. Check the radar and reticle pixels, DOM, clipping, steering, Backspace, section switch, F1, First Watch, guided ammunition and original card. Front-quarter trials use calibrated holds; aft trials choose arrows from only the live Wind, Lead and AIM text. No trajectory search. The manually advanced clock makes the on-screen FPS unsuitable for performance conclusions.
* `verify.py`: require a complete red/green proof pair, matching inputs and scene resources, unchanged control logs/shot data, expected patch scope and SHA-256, clean browser exits, captured PNG hashes and populated WebGL frames. Build pixel-checked crops and compute summary counts. Running without parameters rechecks and regenerates the delivered comparison and summary from the preserved runs.

The check is deliberately focused on sight direction and usability, not damaged rigs, lap timing or wind-force tuning. Unity Editor and packaged client layout/transport are out of scope.
