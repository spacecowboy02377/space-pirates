# Rig Trial · measured shared C# rules

CPU only, 30 Hz World.Step. No Unity, renderer or network. [Protocol and interpretation](../../Tests/RigTrial/README.md).

## Sailing from rest

540 paired port/starboard runs. Same +X heading, throttle input and 3 frame seeds per wind class on every hull. Speed = mean m/s in second 6, turn = actual degrees in second 7 at full helm. No AI, upgrades or artificial wind. [Frame-level pairs](courses.csv).

|Hull|Clean head / cross / tail|Tail vs head|Tail gain m/s: clean / F24 / FA48|Clean turn °/s|Worst repaired Δ m/s / °/s|
|---|---:|---:|---:|---:|---:|
|02 Keelwing|37.80 / 43.71 / 49.44|+30.8%|11.64 / 9.46 / 2.06|56.72|0.000 / 0.000|
|05 Silk Knife|41.31 / 47.68 / 53.77|+30.2%|12.46 / 10.20 / 2.24|56.72|0.000 / 0.000|
|10 Shearwater|32.57 / 37.75 / 42.88|+31.7%|10.31 / 8.30 / 1.78|45.26|0.000 / 0.000|
|24 Secondhand Ghost|35.18 / 40.73 / 46.17|+31.2%|10.99 / 8.89 / 1.92|56.72|0.000 / 0.000|

F/A = fore/aft loss per curtain; FA = both. 24 is one measured cannon tear; 48 is two. D = controlled drive loss. R rows in CSV walked to each socket, deployed each tool, waited for all robots and retraced both turns from the identical start frame. All losses vs same hull/phase clean, averaged over paired runs.

|Damage|Speed loss|Turn loss|Rigging left|
|---|---:|---:|---:|
|F24|21.75%|13.09%|78.2%|
|A24|21.75%|13.09%|78.2%|
|FA24|43.55%|26.18%|56.4%|
|F48|41.91%|25.20%|58.0%|
|A48|41.91%|25.20%|58.0%|
|FA48|83.96%|50.40%|16.0%|
|D24|23.93%|0.00%|100.0%|
|D35|34.91%|0.00%|100.0%|
|D37|34.91%|0.00%|100.0%|
|D38|100.00%|100.00%|100.0%|

## Same muzzle angle, opposite solar gusts

Signed +X displacement (m), head / tail phases **3570 / 5670**. Mean of 02/05/10/24, port slot 4, same +Z bore. Direction verified within 1e-6 by legal trim, not a bolt edit. Interpolated crossings, 420 m stationary lock; missile guidance stays on. [Per hull](curves.csv).

|Weapon|100 m|200 m|300 m|
|---|---:|---:|---:|
|Cannon|-2.90 / +2.76|-11.31 / +10.74|-25.16 / +23.75|
|Missile|-3.25 / +3.09|-9.40 / +8.94|-14.92 / +14.08|
|Bullet|-1.53 / +1.46|-5.83 / +5.53|-12.85 / +12.14|
|Laser|-1.18 / +1.12|-4.36 / +4.13|-9.50 / +8.98|

## Proximity: chance of any damage, not an assumed damage multiplier

24,576 fresh-world shots. 256 per cell (64 seeds × 4 matched hulls). Hull-centre lock, default aim, both sides, varying orbital positions and headings. Moving targets cross at 19.4–33.8 m/s. [Per-hull ranges, zones and damage](range.csv). Percentages are for this grid, not live-player odds.

|Weapon|Still 65 → 450 m|Crossing 65 / 150 / 300 / 450 m|450 m marked crossing|Near-only / far-only¹|Loss per hit|
|---|---:|---:|---:|---:|---:|
|Cannon|100.0% → 11.3%|100.0% / 97.3% / 29.3% / 10.5%|49.2%|229 / 0|24|
|Missile|100.0% → 77.3%|100.0% / 100.0% / 100.0% / 4.7%|4.3%|244 / 0|31|
|Bullet|100.0% → 41.0%|100.0% / 100.0% / 85.9% / 27.0%|82.4%|187 / 0|9|
|Laser|100.0% → 71.9%|100.0% / 100.0% / 93.4% / 54.3%|93.0%|117 / 0|17|

¹ Same crossing, unmarked: 65 m hit and 450 m miss / the reverse. Combined 1024/1024 (100.0%) → 247/1024 (24.1%); marked far 586/1024 (57.2%). Loss is the struck section’s value, not necessarily hull HP. No per-hit falloff observed.

Missile hits out of 256 at **300 / 350 / 400 / 450 m**: stationary 256 / 221 / 213 / 198; crossing 256 / 40 / 25 / 12; marked crossing 256 / 58 / 27 / 11. Spotting is not a guaranteed improvement for a given weapon or course.

## Broadside limits: target lock vs actual launch

1152 neutral-trim checks across all eight mounts, four hulls and four rounds: 384 accepted, 768 refused. Outward target dot .119 refused / .121 accepted near bow and stern. Opposite side and dead ahead/astern refused; 509.9 m admitted / 510.1 m refused. Refusals cost no ammo, cooldown or combat timer.

**FAIL — inward-launch guard:** 8/8 inward launches, 8 hits on the opposite-side ship; 0/8 with neutral trim. Direct locks on that ship were denied. [Per-shot evidence](trim.csv).

Repro: frame 0, aft slots 6/7, cannon, legal 180 m hull lock at +.121 outward dot toward the bow. Place a second hostile 115 m ahead and 7 m opposite the mount. Set horizontal trim +1 port / −1 starboard. This checks the direction **at launch**, not later wind drift, and does not claim self-damage.

