# Parallax — offline tactical HUD checks

From here, with the .NET 8 SDK, Node 20.11+ and the project's existing `Playtest/node_modules`:

```sh
node --disable-warning=ExperimentalWarning run.mjs
```

This tests current source, writes `../../Evidence/Parallax/results.json` and exits nonzero on any broken contract. `--candidate` is the historical pre-integration A/B path; its exact-site guard intentionally rejects drift. No install, shared build, game host, editor, save, browser, WebGL context or network is used. A private, empty restore feed and per-run scratch tree are created under `Evidence/Parallax`; scratch is removed on exit.

- `Packets.cs` creates local `GameSession` instances, uses `Instruments.Press/View`, real `World` damage, helm and boarding commands, and serializes one independent frame per observation. Standard starts cover all four designs. Additional controlled ship placements make signs and boundary distances unambiguous. One unassisted voyage sails by a stationary rival with watch AI disabled, crossing both sight boundaries and passing the port's antipode.
- `sink.mjs` records real `Readout.paint`/`radar` DOM and Canvas operations and `Ocean.snapshot`, `observe`, `scopePaint`, pointer handlers and `Vessel.snap` using Three's actual camera matrices. Empty groups replace art. Projection checks use the independent reflected simulation position and analytic known hull axes, not a second call to the marker calculation. The native run compiles `CanvasHud.Radar` and `Tag` method bodies from the project against `NativeHud.cs` (drawing recorder, simple vector operations and a controlled stern-looking perspective lens). This is a CPU test of native HUD logic, **not** a Unity Player or GPU test.
- `verify.mjs` distinguishes the home hull's bow-up tactical frame from the occupied deck and from the screen. A positive lateral offset must plot to the right, bow up; a screen arrow must follow camera-local X **before** perspective division, which reverses X behind the lens. Distances on the chart are straight-line metres. Local radar positions retain their own frontend scale; for out-of-range retained contacts the expected radius is the pin rim (74 drawing units). A true overhead contact is not forced outwards. For an exact antipode the trial uses the bow fallback in line with `World.Navigate`.

The sink now lets `Ocean.snapshot` construct actual `Vessel` instances with their motion histories, `Debris` and a real `Manometer`; only art, rendering and DOM services are replaced. A controlled 1600×900 CSS-pixel obstacle set follows the visibility of `Readout.paint`; this is **not** a browser layout measurement. Boarding samples distinguish the home pressure card, the occupied cabin dial (including its 28 kPa alarm), the chart lock and the same-layer defender. The gold lock must disappear on switching decks. Renderer-cache release and cabin hiding are verified on reset.

In `results.json`, `counts` and `failures` group assertions; `samples` stores chart/lock/radius and boarding witnesses, `turns` settled camera headings, `drag` pointer-driven motion, `transitions` target changes. A failure's `example` is the first witness, not an estimate of play frequency.
