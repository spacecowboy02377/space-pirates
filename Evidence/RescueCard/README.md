# Damage control · offline proof

Deliverable: `Docs/Damage-control.html`. Open it directly; the document needs no companion files, scripts, font files, server or game client. Print portrait, double-sided, long edge. Keep browser headers and footers off. The front is the diagnosis sheet; the reverse walks through a single Hull −24 hit.

**Verified output:** `proof-75vYP3/` contains `Preview.jpg`, full-height desktop / tablet / phone captures, print-media captures, Chromium-generated `A4.pdf` and `Letter.pdf`, and `checks.json` with the document hash and measurements. Both PDFs have exactly two pages with backgrounds disabled. Their extracted text contains the expected first and last sections on the intended sides. The print JPGs show the CSS content area, not physical paper margins.

- Local Chromium, hardware graphics and WebGL disabled, offline context. All 29 inline images decoded. All 15 screen widths (320–1920 CSS px) passed overflow checks. Local anchors were exercised at phone and desktop sizes. No network requests or console errors. No live player was used.
- Reviewed the two print faces and responsive captures for cropping, contrast and legibility. Design check: 0/10 generic-template tells. The comparison uses matching exterior viewpoints, then a close-up of the stitches. The shot log pairs a scene with the same frame’s gauge and status strip. No invented HUDs.
- `Frames-094140/index.json` records the source hashes, crop rectangles and selected non-personal readings for the real `Evidence/DamageControl` case. The five screenshots belong to the same recorded hit. The 68 kPa trough is the completion checkpoint just before the 69 kPa residual-skin frame. The zero-tank and underside details belong to a separate oxygen test, not this hit. All 19 stored crops were checked against their source pixels. `Frames.png` is a contact print of the case and suit details.
- Exterior jets, stitches, placement, welding and the seal bars use `Evidence/BreachFX/*-flight.png` and `render.json`; these close-ups illustrate separate visual states, not extra frames of the worked hit. Room cutaways come from `Evidence/Fitout`. The full-gauge reference is cropped from `Evidence/BridgeDeck/release/02-Guide.png`. The emblem comes from `Playtest/src/mark.svg`.
- Controls and mechanics were checked against `Docs/Field-guide.md`, `Playtest/src/{flight,hud,breach-fx}.js`, and the shared rules in `Unity/Assets/Scripts/Session/{Instruments,Panels,Telemetry,Triage}.cs` and `Simulation/{Damage,Exchange,Fleet,Navigation,WalkUp}.cs`. The ship HUD rounds gas up; post-seal advice rounds down. Use the current commands and captured HUD rather than the older prompt-regression write-up.

## Rebuild from the project root

```text
python -B Tools/RescueCard/build.py
node Tools/RescueCard/verify.cjs
```

Uses the installed Pillow, Playtest’s `playwright-core`, local Chrome or Edge, and `pdftotext`. Verification makes a fresh `proof-*` directory. The build only replaces its own marked HTML. `freeze.py` is a one-time capture utility, **not** part of a routine rebuild: QA can overwrite source screenshots under the same filenames. It refuses unknown frame hashes or an existing destination. Review new positions, values and labels before freezing another case; keep each source set separate.
