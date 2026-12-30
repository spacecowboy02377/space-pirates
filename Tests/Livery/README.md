# Fitted Harbor livery

**Integration (stage owner)**

- Unity `OrbitalStage.Characters`: after obtaining or replacing `item` and before `fencing.Draw`, call `Livery.Fit(item,p,w.Find(p.ship));` for each visible hand, including reused bodies. Unity actor destruction removes the child. `Livery.Remove(item)` is only needed when retaining an undressed actor. At the end of the last `OrbitalStage.Dispose` (after `kit.Dispose()`), call `Livery.ClearCache();`.
- Flight `stage.js`: `import {fitLivery,clearLiveryCache} from './livery.js';` In `Ocean.snapshot` immediately after selecting or replacing `guy`, call `fitLivery(guy,p,w.ships.find(a=>a.id===p.ship));` for each visible hand. Dropping the entire actor is enough; `removeLivery(guy)` is available for pooling. In the single-stage client call `clearLiveryCache();` at the end of `Ocean.reset` after clearing actors. Don't dispose wearable resources on individual despawns.
- Use each hand's **home** ship, not the viewer, boarding target, or current room. Prize ships inherit leader colours. A missing snapshot falls back to the home ID, then the first house. No actor changes, simulation fields, URLs, manifests, save data, or warmup assets required. The only new owned child is `Livery`. Reserve that name.

**Offline checks** (from `D:/space pirates`)

```text
python -B Tools/Livery/pattern.py --check
python -B Tests/Livery/check.py
node Tests/Livery/render.mjs
python -B Tests/Livery/pixels.py
```

`pattern.py` without `--check` regenerates only the marked client tables. `check.py` invokes local Roslyn directly with real Unity and cached HDRP references, compares C# and JS geometry and both palette rows, and exercises `Harbor.Create` and `Livery.Fit/Remove/ClearCache` against a test-only native API recorder including deferred destruction. `node Tests/Livery/flight.mjs` also runs alone on real Three.js objects. The isolated WebGL harness uses offline request fulfillment and a temporary profile; it neither serves a site nor launches a game session. These checks do **not** verify native HDRP rendering or player integration.

**Reading `Evidence/Livery`**

- `aft.png`, `fore.png`: captain, officer, crew (3/2/1 chevrons per shoulder). `watch.png`: the real 12-hand launch roster. `houses.png`: first four house colours, mixed ranks.
- `cabin-720.png`, `deck-720.png`, `cabin-1080.png`, `cabin-hdr.png`: staged muster, actual Flight walking camera, with `-plain` baselines. `hbr-webgl.png` is C# geometry and Harbor HBR1 bodies projected at Unity camera settings **using WebGL**, not a Unity screenshot.
- `equal-720.png`: unscaled 100×90 crops at the same far-row point, in `roster.json` order. `controls-720.png`: fixed crew body, ID, lighting and camera; rows 1–3 are factions 1–12, last row mutiny then 1/2/3 chevrons on that body. `controls-Officer-720.png` and `controls-Captain-720.png` repeat the 13 faction tests on the real ranked bodies. `readability.json` measures these renders; a difference means a sum of absolute RGB8 deltas of at least 80, not a human recognition rate.
- One opaque mesh per actor and one material per house. Personal cuts repeat every 64 IDs per rank; houses cycle every 12 faction IDs plus the broken red/ivory mutiny mark. `webgl.json` lists actual submissions including HDR's second pass. Payload byte counts exclude object, driver and allocator overhead.
