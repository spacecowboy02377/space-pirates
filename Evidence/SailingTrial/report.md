# Sailing trial · launch to one signed revolution

104 laps, 92 inside 120–300 s; exceptions: 7 at partial throttle, 5 with unpatched damage. 200 ore stops and 40 docks passed. The 88 runs excluding partial-only and watch-off took **152.1–291.6 s**. Stock ships, no initial-condition edits. [Commands & method](../../Tests/SailingTrial/README.md) · [lap table](laps.csv) · [raw gate positions](gates.csv) · [order log](orders.csv) · [sources](inputs.sha256).

Seconds, favourable / adverse direction, **including** starting turns or matched waiting, decisions and setbacks. Columns are separate voyages. `Chart` and `Browse` allow 2 and 8 seconds per selection; the timer ends at 360°, not at docking.

| Hull | Chart | Browse | Direct | Zigzag | Hit: auto | Hit: off | 52% sail |
|---|---:|---:|---:|---:|---:|---:|---:|
| 02 Keelwing | 170.7 / 223.3 | 204.0 / 258.7 | 163.8 / 204.8 | 171.2 / 214.4 | 179.8 / 218.2 | 271.9 / 339.0 | 310.7 / 388.0 |
| 05 Silk Knife | 159.7 / 207.1 | 190.7 / 241.6 | 152.1 / 189.0 | 161.1 / 198.3 | 165.5 / 202.8 | 249.4 / 309.5 | 286.0 / 355.7 |
| 10 Shearwater | 199.2 / 256.3 | 228.3 / 291.6 | 190.7 / 237.3 | 199.1 / 245.7 | 206.1 / 252.6 | 313.2 / 389.5 | 360.4 / 448.9 |
| 24 Secondhand Ghost | 184.6 / 238.9 | 215.6 / 274.1 | 173.4 / 218.2 | 186.7 / 232.0 | 191.5 / 234.4 | 291.5 / 360.5 | 332.5 / 417.2 |

- **Motion, not yaw.** Zero progress spinning in place; astern subtracts progress. All runs crossed four ordered quadrants, passed within 3.8° of the antipode, strayed at most 5.99° from the launch plane and closed within 69.07 m. [Controls](controls.csv).
- **Wind matters; beating is optional.** Direct headwind added 36.8–46.6 s over tailwind. The zigzags crossed the wind 8–13 times upwind or 8–18 times downwind. They added 7.4–13.7 s versus the same-direction straight runs, never improving net progress here. No mandatory no-go angle: the current drive still pushes into wind.
- **Damage.** A rival’s lance hit the fore curtain. One-second turns, intact → hit: 02: 56.7° → 43.7°; 05: 56.7° → 43.7°; 10: 45.3° → 34.9°; 24: 56.7° → 43.7°. Auto repaired the curtain in 19.3–20.2 s and the next steering test matched intact; resuming the watch after a delay took 30.1–31.0 s from impact. Over five minutes on standby: 02 retrograde 339.0s, 05 retrograde 309.5s, 10 prograde 313.2s, 10 retrograde 389.5s, 24 retrograde 360.5s. [Paired steering](steering.csv).
- **Novice controls.** A 0.6 s W press latched 52% and took 286.0–448.9 s. Topping up after 12 s brought it to 156.9–242.4 s. A steering nudge or another Enter cancels the pilot, **not** the throttle: 132.1–219.0 m travelled in four seconds versus 11.6–19.0 m with C. Enter replotted the same selection. [Berths](legs.csv) reached 36.9–53.4 m, at 0.25–0.97 m/s after one second. [Docking](dock.csv) after the lap took the total to 167.4–303.6 s. Dockings past 300 s: 10 browse retrograde.

The field guide, Stations and F1 have the correct control directions. **One wording fix:** the short helm tip says `Q / E climb`; use `Q / E descend / climb`. No shared text changed. Simulated inputs and HUD data, not a human study or a renderer test. These measurements are not a universal guarantee for other altitudes, upgrades, weather phases or damage loads; see [CircuitBalance](../CircuitBalance/report.md) for the earlier separate grid.
