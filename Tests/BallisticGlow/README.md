# Incoming Salvos / offline replay

This complements `Tests/SalvoSight`. Its old daylight and night exposures are outgoing, from the helm, without the HUD. This study observes the *target* on the starboard watch. It uses source clients, not a packaged Flight site or a Unity render. Keep the earlier evidence read-only.

## Reproduce from the game root, Git Bash

Use a fresh **native** `C:/.../BallisticGlow-...` path under private scratch, outside this project, for `TMPDIR`. Set it before starting any command. Requires the existing local .NET 8 SDK, reference DLLs from `Tests/Salvos/bin/Release/net8.0`, Playtest node modules, read-only Stage-P art, Chrome, NumPy and Pillow. No install, server, player, shared build, microphone or save. `--native` uses the Windows WebGL adapter; the default matches SalvoSight's SwiftShader. Run browsers serially.

```bash
set -e
: "${TMPDIR:?set TMPDIR to a fresh BallisticGlow scratch directory}"
export TMPDIR TEMP="$TMPDIR" TMP="$TMPDIR" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1
t=Tests/BallisticGlow
dotnet build "$t" -c Release --disable-build-servers --artifacts-path "$TMPDIR/art" -v:q
dll="$TMPDIR/art/bin/BallisticGlow/release/BallisticGlow.dll"
dotnet "$dll" "$TMPDIR/incoming.jsonl"
dotnet "$dll" "$TMPDIR/planet.jsonl" --planet
node "$t/paired.mjs" incoming
node "$t/paired.mjs" planet
python -B "$t/contracts.py" contracts

# Fast single check: use separate, unused labels, e.g. 'focus-quick'.
node "$t/run.mjs" focus-quick --native limit-2 long-2
python -B "$t/measure.py" focus-quick --check

# Full before/after study. Labels with 'lean', 'quick' and 'nearest' select
# 720p, first nine in-flight ticks, and extra pre-hit composites respectively.
pair() {
  local a=$1 b=$2; shift 2
  node "$t/run.mjs" "$a" --reference "$@"
  node "$t/run.mjs" "$b" "$@"
  python -B "$t/measure.py" "$a"
  python -B "$t/measure.py" "$b"
}
pair stock trial raid-02 raid-05 raid-10 raid-24 watch-1 watch-2 watch-3 close-2 mid-2 long-2 limit-2 close-0 mid-0 long-0
pair stock-lean-quick trial-lean-quick limit-2 long-2 mid-2 watch-3 long-0 raid-02
pair sun-stock-quick sun-trial-quick --planet
pair native-stock native-trial --native
pair nearest-stock nearest-trial --native watch-1 watch-2 watch-3 close-2 close-0 mid-0 raid-02
python -B "$t/report.py"
```

`report.py` validates both High floors and writes plates, frames and capture provenance to `$TMPDIR/comparison` only. Use `measure.py native-stock --check` separately to reproduce the original failure. `--reference` substitutes only the SalvoSight-hash-matched JS module from the FleetPerf archive in memory. A fresh run compares it against the current JS and managed batch. To additionally compare two actual managed tapes retained across a change, call `paired.mjs trial stock` with `trial.jsonl` and `stock.jsonl` in scratch. JS reflects X once; the paired check uses the production interleaved buffer, not a second implementation.

## What is measured

- `Record.cs` orders real shots, confirms swept impacts and relays 10 Hz `GameSession` snapshots in memory. The controlled runs set initial formation and clock only. Three legal 102 m lookout delays, battery repeater/cannon ranges, crossing shots over both hemispheres, and the first natural Raid attack on four hull designs. Long shots are **not** fired from the range-limited lookout. No server or saved game is needed.
- `view.js` uses real Ocean, scope and Readout with fixed time, optics history and 30 Hz draws. Compare the live composite with only the measured flying round omitted in its control; leave launch, events, other FX and HUD intact. Each version gets its own control. The 12 px aperture follows the independently projected authoritative head. Measure maximum absolute 8-bit RGB-channel difference, not scene luminance. `pixels24` continues the earlier presence test; `pixels60` is a strong-signal diagnostic, not a human-recognition score. The new High check requires ≥4 strong pixels on each of the first three unobstructed ticks in the 400/510 m fixtures. It is not a gameplay threshold.
- `frames.csv`: `first` = first received tick, `frame` = most recent packet, `hit` = actual server impact tick, `range` = shot to observing ship, `eye` = shot to camera. `visible` means aperture within the frustum, not unoccluded. `covered` checks the centre against HTML rails, `gateMetres` records a nearer berth-gate intersection. `raw` = WebGL, `view` = WebGL + scope, `screen` = browser composite including HTML at selected ticks. Blank measurements mean no sample, not zero. The HUD hash covers the central 300 × 160 scope pixels. Hardware dithering under an opaque rail can differ by one byte.
- `contracts.py` runs the existing Salvos assertions in scratch, never in `Tests/Salvos`. The old 96-shot stress setup accelerated hand delay but predates the per-mount timer; only that fixture also clears `postReady[slot]` beside the other cooldowns. No gate, production timer or real shot is altered. `--reference` selects the archived Flight module for the studio render only. `--software` is diagnostic: on this host the historical 10-orbit laser test gives 24 pixels on SwiftShader versus 27 on the original D3D11 adapter, with either version. Its strict >24 assertion is unchanged.
