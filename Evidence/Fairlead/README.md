# Fairlead · Fitting the figureheads to Flight 04.1

[Play](../../START-HERE.md) · [04.1 checks](../Release041/RESULTS.md) · [Before](../CrestCurrent/Release04/results.json) · [After](../CrestCurrent/Release041/results.json) · [Checksums](SHA256SUMS.txt)

The figureheads are **visual fittings** seated on the ship's moving sections. Gun positions, collision surfaces, approved hulls, sail cuts, rules and rewards have not moved. This is a correction to where a projectile appears to cross a fitting, not a weapon buff. The old 43 ordinary contacts all went on to damage the opponent. The same 7,528 launch cases produced 6,755 hits and 773 misses under each fit. The audit treats deliberate relief grazing separately.

| Original model · current fitting | Fitting triangles | Ordinary contacts 04 → 04.1 | Deliberate crossings | Launches / hits |
|---|---:|---:|---:|---:|
| [02 Keelwing](../../Art/Heraldry/02/proof.png) · sweep the lapis quills inward beside the astrolabe | 5,498 | 2 → 0 | 1 → 1 | 1,712 / 1,544 |
| [05 Silk Knife](../../Art/Heraldry/05/proof.png) · retain the existing fitting | 5,306 | 0 → 0 | 7 → 7 | 1,708 / 1,571 |
| [10 Shearwater](../../Art/Heraldry/10/proof.png) · fold the scarlet wings down to the rail | 5,292 | 40 → 0 | 33 → 23 | 2,392 / 2,096 |
| [24 Secondhand Ghost](../../Art/Heraldry/24/composite.png) · reshape the pierced arch and seat the vial | 4,852 | 1 → 0 | 2 → 2 | 1,716 / 1,544 |

### What the test sees

- The strict cases were two 02 lookout paths, 24 helm launches and 16 lookout paths on 10, and one 24 incoming shot. The 5,184 gun launches had no battery self-contact in either version. Of 1,190 deliberate grid shots, 33 still touch raised trim. The remaining 05 and 24 incoming *width* samples (34 and 6) are supplemental, not centreline hits. The Flight renderer also draws transparent flash cards: 62 on 05 and 60 on 10 overlap trim. Neither glass nor a flash is a second cannonball.
- [10 registration](../../Tests/FirewakeFit/README.md): all 28 saved ordinary line contacts and 24 solid launch overlaps clear the remount. No contact on the recorded walk or scanner sweeps. Minimum axis reserves increased from 6.097 to 6.175 m at the guns and 0.425 to 0.959 m at the lance. Captain walk and scanner gaps increased from 30 to 69 mm and 277 to 451 mm respectively. [Dimensions](fit.json) · [Clearance plate](clearance.png) · [Commands](trials.json). The plate and projection use the early Firewake control, **not** a literal 04 screenshot. [Projection](projection.json) measures the smaller cheek and unchanged crown from fixed views.
- The 10 raking grid lost 14 cells and gained four, rather than improving everywhere. First crossings with a simulated miss stayed at 16. [Archived controls](Original.zip) include the actual 04 fittings, with [inventory](Original.sha256). [04 portraits](Portraits-04.zip) and [rejected high mounting](High-rail.zip) are separate from production inputs.

### A second test that changed the design

[Three angles](../../Tests/Fairlead/angles.py) uses 64 × 48 launch coordinates at each of three offsets against 10. The real simulation records 4,447 impacts and 4,769 misses. Compare how often the art is crossed, then whether that crossing precedes the base model, then whether the simulation registers no wound. The last column is a proxy for a hit that could **look** as though it should have counted. It isn't a count of broken hit detection or an estimate of live-play frequency.

| Same 9,216 paths | Any trim | Trim first | Trim first, no wound |
|---|---:|---:|---:|
| 04 | 802 | 567 | 185 |
| [High rail, rejected](angles.json) | 1,134 | 754 | 654 |
| [04.1, retained](angles-refit.json) | 496 | 271 | 167 |

No-wound splits for 04 → 04.1: −38 offset **64 → 59**, straight **31 → 33**, +38 **90 → 75**. All tests sample finite paths, not all possible orientations. Close deliberate grazes remain possible; the decorative relief is not an extra damage surface.

### Reproduce from the full workspace

Use a fresh empty path for `--artifacts-path`, not the release records. These are offline geometry, .NET and web renderer checks, not Unity player results.

```sh
python -B Tests/CrestSafety/audit.py --artifacts-path Evidence/CrestCurrent/FreshCheck
python -B Tests/Fairlead/angles.py
python -B Tests/Fairlead/release.py
sha256sum --check --quiet Evidence/Fairlead/SHA256SUMS.txt
```

The [two-build comparison](graph.json) verifies the previous and current distribution payloads, not just a list of file names. The Flight ZIP differs only in `flight.js` apart from its checksum list. Substituting the archived art at the **source** boundary reproduces the old bundle; no new modules or dependencies were loaded. All other site files and the executable match. In Unity the only six changed payloads are `Heraldry/{02,10,24}.bytes` and `HullPortraits/{02,10,24}.png`. The developer archive also gains generator and QA sources. Do not regenerate `Bench/`, `Original.zip`, `shots.json.gz` or saved receipts during verification.
