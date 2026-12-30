# Moonside trade seals

Attach once to `Harbor.Create("Market")` using `Solar.StallSigns.Attach(market)`. Flight: import `attachStallSigns` from `./stall-signs.js`; store `attachStallSigns(this.market)` after adding the mirrored Market, then call `.dispose()` on permanent teardown, not on room changes. No tick, textures, fonts, shadows, lights, colliders or interaction code. The existing Flight `scopePaint` market labels are redundant with these signs; omit that tag loop to keep the stall faces clear.

The upper relief caps the existing three emblems. The smaller desk terminal covers the medical cross and compass on the counters. Large approach lettering sits between the existing coloured rails; near the desk the player's body crosses this lettering, leaving the counter display readable.

Run from the project root:

- `node Tools/StallSigns/bake.mjs` — after edits to `Playtest/src/stall-signs.js`, replace only the compressed die in `StallSigns.cs`. Add `--check` to detect drift without writing.
- `python -B Tests/StallSigns/check.py` — run production C# with recording engine bindings via the installed .NET SDK, compare every triangle to Three, test the real GLB and HBR1 mounts, entry projection, visibility and resource disposal. No editor or game process.
- `node Tools/StallSigns/view.mjs` — offline, blank-page WebGL rendering of Market + Captain using the actual Flight walk camera and optics. Uses local art passed in memory; no server or browser network. The two JPEGs in `Evidence/StallSigns` are the full entry frame and three centre crops at vendor range, without HUD. Override Chrome's location via `GAME_BROWSER` if needed.
