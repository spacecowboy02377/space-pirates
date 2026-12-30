# Private match — offline action guide QA

Open `../../Docs/Private-match.html` directly. The guide itself has no scripts, inputs, images to load, network calls or storage. The orbital emblem is inline from the game's `Playtest/src/mark.svg`.

| Headless browser | Run | Result |
| --- | --- | --- |
| Chrome 159.0.8154.113 | [checks](proof-eaAs2d/checks.json) · [A4](proof-eaAs2d/A4.pdf) · [Letter](proof-eaAs2d/Letter.pdf) | Passed |
| Edge 159.0.4402.78 | [checks](proof-DI5v2g/checks.json) · [A4](proof-DI5v2g/A4.pdf) · [Letter](proof-DI5v2g/Letter.pdf) | Passed |

Reproduce with `node Tests/PrivateCard/check.mjs` from the project root. Set `GAME_BROWSER` for a different installed Chromium executable. Uses existing Playwright Core, Python for the package list and `pdftotext` on PATH. Each run makes a new `Clean Flight/Docs` under a unique proof directory. It starts with **only** the action guide. After screen and print tests it adds just the referenced manuals and follows the four relative links. No game, server, microphone, GPU or physical printer used.

Both runs covered 14 sizes (320–1920 px), six section jumps, return to top, keyboard focus, 44 px link targets and horizontal overflow. Both paper formats produced exactly two portrait pages at 12 pt minimum with backgrounds off. PDF text was checked against the rendered content of each side. `*-preview-*.png` shows CSS print emulation, not a physical print scan. The screenshots and PDFs are accompanied by the tested file hash in `checks.json`. No external loads or console errors.

Visual review: 0/10 generic design tells. The guide uses Flight's cream, brass and aqua palette, with the local manual's serif headings, keycaps, running heads and ink-saving print style. Small-screen heading wrap and print clearance were corrected and retested.

## What the wording follows

- `Playtest/src/{index.html,flight.js,hud.js,audio.js}`: actual modes, berth labels, ship number versus design, guest count, push-to-talk, mute and distinct failure screens.
- `Playtest/Host/{Program.cs,Bridge.cs}` and `Unity/Assets/Scripts/Session/{Direct,GameSession,Codec}.cs`: separate local deck and TCP match, admission rules, same-bridge retry, temporary reservations, voice range and market boundary. A solo ledger stores the accepted contract, **not** its in-flight progress; this is more precise than the workspace README.
- `Unity/Assets/Scripts/Simulation/{Fleet,Watch,Navigation,Prize,Guns,Exchange}.cs` and `Session/{Instruments,Panels}.cs`: rank succession versus host lifetime, active orders, shared mining, gun handoff and relaunch. The boarding drill remains in `Stations.html`.

**Integration boundary:** At verification, `Tools/package.py` included `Docs/Stations.html` and `Docs/Field-guide.md`, not `Docs/Shipyard.html`, `Docs/Damage-control.html` or the new `Docs/Private-match.html`. Only allowlisted targets were linked. The release owner needs to add the new guide to the docs list and release expectations before shipping. These runs are clean-folder tests, not an archive or gameplay test.
