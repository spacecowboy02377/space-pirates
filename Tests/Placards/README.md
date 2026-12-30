# Deck placards — integrated Flight and Stage-Q

[Stage-Q captures](../../Evidence/Placards/stage-q/proof.png) · [Stage-Q run](../../Evidence/Placards/stage-q/run.json) · [Flight and managed comparison](../../Evidence/Placards/comparison.png) · [Screen geometry](../../Evidence/Placards/placements.json) · [Shared-file proposals only](../../Evidence/Placards/parent-integration.diff) · [Measured preview](../../Evidence/Placards/parent-preview/README.md)

## Run from `D:/space pirates`

```text
python -B Tests/Placards/check.py
python -B Tests/Placards/check.py --render --stage-q
```

Use the existing .NET 8 SDK, Python/Pillow, Node and Playtest dependencies. Chrome defaults to the local Google Chrome installation; `GAME_BROWSER` can specify its executable. No package restore, Unity player, installer or shared build. Temporary compiler and browser data live under `Evidence/Placards/isolated-*`.

- Default: production rules, instruments, `CanvasHud`, `TacticalDisplay` and `Placards`, using the NativeLayout CPU lens/surface in a disposable directory. `wire.py` extracts the camera methods and supplies unused recorder defaults, **not** HUD or marker adapters. Runs 48 managed repaints, 900 Flight camera poses, edge, crowd and rail tests, and 320 reversed-order cross-language stress frames.
- `--render`: offline Chrome with CPU SwiftShader, the current Flight source and actual assets. Runs the same 16 scenarios at 800×520, 960×600 and 1280×800. Checks projected bodies, off-camera guards, callsigns, measured captions, HUD collisions, pressure angle, low flag and projected bezel against scope pixels. `flight-*` are browser screenshots. `managed-*` rasterizes real C# draw operations on a Flight backdrop only where cameras agree; **not a Unity capture**. `pixels.json` contains crop luminance samples (brightest percentile vs median, not an accessibility audit) and settled `scopePaint` timings, not FPS. `test-run.txt` records the combined run.
- `--stage-q`: opt-in. Requires `Evidence/Builds/Stage-Q`. Refuses an occupied `127.0.0.1:39512`; spawns only its own `SolarCutthroats.exe --no-browser --port 39512 --saves <absolute, fresh Evidence/Placards/stage-q/saves-…>` and verifies the served Flight bundle against the package manifest. Uses fresh Chrome contexts, no mic, disabled sound, Lean graphics and solo mode. Finally closes Chrome, stops the owned process, removes its saves and rechecks the bind. Do **not** run a second copy concurrently.

## What the evidence means

`stage-q/live-*` shows two independent solo raids (800×520 and 1280×800). The browser disables the drive, approaches, boards, selects the opposing captain in Crew and fires the sidearm. The test checks public ID, `foe`, `pick`, actual HP loss and the settled strip. `run.json` preserves transient strip/placard pairs as well. `first-strike-lag*` is the earlier failing frame, not the final settled run.

`stage-q/replay-*` uses the **unmodified packaged Flight** page in a separate browser context. Playwright locally replays packets recorded from `Probe.cs` through an intercepted socket. No multiplayer host or peer is used. Includes defence, incoming and outgoing boarding, hits, long-name selection, friendly selection fallback, deck change, personal repair, off-deck mutineer, two rebels called Rook, retargeting P2 → P3, inverted keel, normal and depleted pressure, and a below-deck duel during repairs. The C# scenarios drive real rules/commands with controlled spawns, damage and staging. The browser checks all eight gold strokes with canvas pixels, displayed HP, distinct IDs, pressure vs air, competing repair labels, clipped captions and HUD intersections. `dial-pixels.json` independently checks needle direction and low flag on six full screenshots. The package predates the new side-fit fix; use `--render` plus the paired geometry tests for current source.

`Evidence/ScreenQA/2026-12-29T10-49-32-794Z-WqyXYk/board-Beacon.jpg` is the original boarding witness, not a save. The recreated 960×600 view has Rook's crown at (187,295) and feet at (209,331). The estimated port hull contact projects at (163,265); the native defence deck outlet is (141,263). The existing `legacy-*` screenshots and `integration.diff` are historical pre-merge evidence. **Do not apply the old adapter.** `parent-integration.diff` contains only follow-up suggestions for the owners of shared files; the tests do not install it.

## Placement contract

Reuse a single solver: `begin` → `avoid` all visible HUD masks → `add` visible candidates with measured advances → `layout` once (PascalCase in C#). Supply CSS/screen pixels from the top left. Null feet mean a square repair pin. Null text protects the local silhouette without a caption. The caller formats the callsign; the solver uses rank and signed ID, never name. Gold marks `foe`, **not** `pick`. The crown is 2.12 m above the displayed feet using ship radial up, reversed below the keel.

Priority: 0 actual foe, 1 personal job, 2 other opponent, 3 unattended leak, 4 active repair, 5 friendly, 6 other damage. Six marks maximum, 24 fit attempts. Try top/right/left/bottom, two sliding rows, then two sliding sides. A side caption can move vertically while the pin and connector stay fixed. This restores `FILLING  3 s` at 960×600 when its centered top is less than four pixels below a fractional HUD rail. Both forced directions have paired tests. Only ranks 0–1 retry at extended gaps and may displace unplaced repair pins. Keep four pixels between protected rectangles, five at the screen edge before outlines. Reject obscured pivots, clipped repair pins and offscreen actors. If a caption cannot fit, only the selected bracket survives; never substitute an opponent or truncate the HP.