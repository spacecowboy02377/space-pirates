# Stage-R · Flight ship selection — PASS with framing advisory

2026-12-29T13:14:57.491Z · CPU/headless Chromium 159.0.8154.113 · http://127.0.0.1:39523 · menu only.
Run from the game root: `node Tests/LaunchProof/run.mjs`. [Detailed evidence](report.json).

| View | Selections (screenshots) | Miniatures checked | Min. bar space (px) | PNG requests | CSP events | Console warnings/errors | Commands sent |
|---|---|---:|---:|---:|---:|---:|---:|
| 1366×768 | [02](1366x768-02.png) → [05](1366x768-05.png) → [10](1366x768-10.png) → [24](1366x768-24.png) → [02](1366x768-02-return.png) | 20 | 2 | 0 | 0 | 0 | 0 |
| 800×520 | [02](800x520-02.png) → [05](800x520-05.png) → [10](800x520-10.png) → [24](800x520-24.png) → [02](800x520-02-return.png) | 20 | 2 | 0 | 0 | 0 | 0 |

Checks: inlined PNG bytes against the four original broadsides; button and label bounds; unmasked containment; painted pixels against decoded images; selected JPEG responses against original cards and stage manifest; ship name, class, speed, crew, ports, accent and alt text. Only the selected hero may request a card.

**Low — Ghost hero only.** The top of the mainmast falls above the viewport. The miniature is unaffected.
- [1366×768](1366x768-24.png): 3.08 px cut; estimated 4.61 px clear at 42%.
- [800×520](800x520-24.png): 2.09 px cut; estimated 3.12 px clear at 42%.
Suggested only: in `Playtest/src/style.css` change the landscape `#portrait[src$="24.jpg"]` rule from `top:41%` to `top:42%`. Estimates use measured geometry; no CSS was changed.

Port released: true; disposable saves removed: true.
