# Solar Cutthroats | Flight 03 acceptance record

This is the Windows x64 single-file .NET Flight player with the WebGL 2 view, NOT a Unity Editor export. This checkpoint is frozen separately from the main playtest while asset work continues. It uses the same simulation code as the Unity project. Start `Builds/Milestones/Flight-03/PLAY.cmd` from a writable location. For a private session all testers should run the same checkpoint on a trusted LAN or VPN.

## Exact distribution

`Builds/Milestones/Flight-03.zip` — 140,921,658 bytes. SHA-256 `1d17c2a475ac6592329f75a8127f14cc67ac24ab4f4260475afdd277ca539d96`. The archive was created from Stage F, using a self-contained win-x64 publish and the release allowlist. All 84 payloads verified after extraction, including 71 web assets. The delivered `flight.js` hash observed over local HTTP was `143f84820a97c8bbeda105c311e38d87316d3407a6b3aaf63ee638cf9a26d1f4` and matched the extracted file. The previously published release client and manifest remained unchanged.

## Played on the extracted package

- `PLAY.cmd` started on a test loopback port. The WebGL smoke run entered the 02 helm successfully at 1440 × 810. The local HTTP/WebSocket contract tested foreign origin rejection, shop interaction, saving and reloading a purchased suit with the deducted credit balance, pause and hit detection. The first harness launch sent a literal backslash-quoted Windows path to `--saves` and produced a write warning. Relaunching the same files with `--saves ../../../Evidence/QA/Checkpoint-03` fixed the argument; the test confirmed an actual ledger file in that disposable directory. Do not point the shop test at player data.
- `Playtest/qa/private.mjs` ran a host, remote officer and rival. Helm ownership, cannon impact tearing a fore curtain, docking lockout, tool placement and hands-free healing, reconnect and host termination passed. Generated microphone signal: 39 frames overheard at close range, 71 of 71 heard nearby after relocating and none beyond the radius. This is a same-machine loopback test, not wide-area latency or physical microphone QA.

## Other runs against the development candidates

- Stage F: `Playtest/qa/prize.mjs all` captured and appointed ships with 02, 05, 10 and 24; both decisions were exercised. The four boardings occurred at 61, 57, 61 and 59 m respectively. Each new ship took an order, released the helm and could be recalled.
- The camera test previously measured the idle port lens looking through its own hull. `Playtest/qa/watch.mjs` saw the fixed lens 2.4 m outside the measured muzzle; inspect `Evidence/QA/Watch/Port-3.png` and `Evidence/QA/Crew-Gunner.png`. The session tests exercise all 32 gun mounts and 16 lookout posts. Stage E's full voyage covered all hulls at 1920 × 1080 on an RTX 3080, homecoming, trading and mining. These samples are not predictions of Unity or heavy-fleet performance.
- `python -B Tools/check_rules.py --network` passed 31 simulation scenarios, session contracts, a 108,000-tick endurance trial, 43 prize checks and direct network play. Four new cases originally failed: replayed release cancelling an independent course; surrendered flagship issuing orders; reconnect seat omitted from recruitment terms; and a caretaker captain exceeding twelve seats. All now pass. The separate Wire suite passed 14 tests and packaging passed four.
- Unity managed runtime and editor contract compilation succeeded. `Evidence/Builds/Unity.log` reports no valid Editor license. No in-engine import, HDRP GPU run or native Windows Unity player is certified by this record.
