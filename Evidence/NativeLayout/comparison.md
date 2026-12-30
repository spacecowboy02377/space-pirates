# Native HUD · managed draw-call comparison

> Historical A/B, before integration. The live `actual.*` files now describe a newer tree; they are not paired with `control.*`. See [the current handoff](Findings.md).

194 scenarios × 10 sizes plus scroll positions: **3505** paired repaints. Flagged: **529 → 0**. No changes to button geometry, command routing, non-projected draws or label text.

76572 visible centre probes and 76572 F2-hidden probes per side; 9430 action rows checked across the viewport matrix. CPU geometry, not a Unity render or actual input dispatch. Counts are test observations, not gameplay rates.

## Earlier button, later paint

`course`: 30, `next`: 4 repaints. Hit rectangles still route. 
Worst single fill: 30.8% of `next` in `orbit/30/65/0/2560x1080/0`. Button `[1538.8888, 123, 128, 31]`, overdraw `[1542.8792, 142, 102, 22]` [x,y,w,h] in logical units.

## Failures per category (not mutually exclusive)

| Contract | Current | Trial |
|---|---:|---:|
| button-over-projection | 114 | 0 |
| paint-over-button | 34 | 0 |
| projection-vs-Radar | 149 | 0 |
| projection-vs-Sail | 209 | 0 |
| projection-vs-readout | 87 | 0 |
| text-over-button | 34 | 0 |
| trim-offscreen | 38 | 0 |
| trim-vs-Sail | 44 | 0 |
| trim-vs-caption | 15 | 0 |

## Panels

| Panel | Repaints | Current flagged | Trial flagged |
|---|---:|---:|---:|
| Watch | 1040 | 529 | 0 |
| Chart | 667 | 0 | 0 |
| Stations | 289 | 0 | 0 |
| Gunnery | 383 | 0 | 0 |
| Repairs | 301 | 0 | 0 |
| Crew | 229 | 0 | 0 |
| Trade | 220 | 0 | 0 |
| Guide | 248 | 0 | 0 |
| Voyage log | 128 | 0 | 0 |

## Viewports

| Size | Repaints | Current flagged | Trial flagged | Smallest button side (px) | Smallest requested font (scaled px) |
|---|---:|---:|---:|---:|---:|
| 800x600 | 277 | 49 | 0 | 18.4 | 7.6 |
| 1024x768 | 277 | 49 | 0 | 23.6 | 9.8 |
| 1260x780 | 419 | 60 | 0 | 29.0 | 12.0 |
| 1280x720 | 419 | 60 | 0 | 26.8 | 11.1 |
| 1280x800 | 399 | 60 | 0 | 29.5 | 12.2 |
| 1366x768 | 419 | 60 | 0 | 28.6 | 11.8 |
| 1920x1080 | 419 | 60 | 0 | 40.2 | 16.6 |
| 2560x1080 | 419 | 54 | 0 | 40.2 | 16.6 |
| 1280x1024 | 263 | 43 | 0 | 29.5 | 12.2 |
| 1080x1920 | 194 | 34 | 0 | 24.9 | 10.3 |

## Warning families

| State | Repaints | Current flagged | Button overpaint | Trial flagged |
|---|---:|---:|---:|---:|
| 4 air leaks | 590 | 339 | 34 | 0 |
| Air depleted | 26 | 0 | 0 | 0 |
| Anchorage | 90 | 8 | 0 | 0 |
| Boarding | 45 | 0 | 0 | 0 |
| Deploying | 35 | 1 | 0 | 0 |
| Disabled | 35 | 8 | 0 | 0 |
| EVA | 26 | 0 | 0 | 0 |
| Enemy surrendered | 20 | 0 | 0 | 0 |
| Extracting | 26 | 7 | 0 | 0 |
| Hostile aboard | 33 | 0 | 0 | 0 |
| Medbay | 41 | 0 | 0 | 0 |
| No warning | 2402 | 166 | 0 | 0 |
| Routing to breach | 25 | 0 | 0 | 0 |
| Split | 111 | 0 | 0 | 0 |

`actual.json` and `control.json` contain input SHA-256s, per-routing-key counts and first witnesses. `control.patch` is the experimental diff only; nothing was applied.
