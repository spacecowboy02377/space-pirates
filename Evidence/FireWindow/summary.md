# Can the lookout get L in on time?

**Yes for some shots, not all.** Take a lookout with **5** and track the firing ship with **T** before it shoots. Tap **L** to intercept. **Space** (labelled “Point defence”) shoots a repeater at the selected ship below 110 m. It never targets the incoming round. **F** marks a rival, not its shot. Check **K → Intercept**, not the generic “Ready” line.

## First projected cue · 250 ms response · 60 Hz display

**Metres on the target readout**, inclusive. Each range passes every sampled launch phase and queue alignment, on all four hulls. “Tight” below it means an early packet or favourable queue can still work. These are timing limits assuming an unobstructed, noticed cue, not measured human performance. Zero RTT still uses a guest’s 10 Hz snapshots.

| Incoming | 0 ms RTT | 100 ms RTT | 200 ms RTT | 200 ms + one more packet |
|---|---|---|---|---|
| cannon | 67–406 | 82–406 | 97–406 | 112–406 |
| missile | 54–485 | 65–497 | 77–508 | 89–514 |
| bullet | 120–514 | 149–514 | 179–514 | 208–514 |
| lance | 113–531 | 135–531 | 157–531 | 180–531 |
| laser | 187–514 | 235–514 | 284–514 | 332–514 |

- **Up close, anticipate.** At 100 m and 200 ms RTT the 250 ms watch can cover cannon and missile on the first cue; repeater, lance and laser are already too fast. If you expect a close volley, cover it *before* launch. A flash can appear in the very packet that reports damage. At 100 m a laser lands in 200 ms: at 200 ms RTT, even an immediate response is too late. A charge spent afterwards does not undo it.
- **Do not reflexively screen a distant missile.** At 510 m the field can expire before interception. In these runs a tap **650 ms after the first cue** worked on all hulls at every RTT; this means total delay, not an extra 650 ms. Do not generalise that delay to faster rounds, shorter ranges or a closing target.
- **Confirm only when there is time.** A second distinct update costs 100 ms. Repeated display frames can be the same packet extrapolated. There is no incoming-shot countdown. An enemy flash is not proof of aim or impact. The fire and “Shot deflected” receipts belong to the shooter.
- **A screen covers the ship**, not one projectile. It is nominally 3.6 s with six shared charges and a 6 s rearm. Use a new L press; there is no queued retry. Do not wait for a 37 m prompt: there is none. Your own field is hidden in the lookout sight. A contact burst is feedback, not an advance warning.

## Per-hull range card

Each cell: **all timings** / *tight nearer band*. From 40 m to just below the tight band, no tested 250 ms first-cue reaction works. The upper ends have different meanings: cannon trajectories can miss, early missile fields can lapse, and launch range is measured from the muzzle, not the ship centre.

| Mirror pair | Incoming | 0 ms RTT | 100 ms RTT | 200 ms RTT |
|---|---|---|---|---|
| 02 Keelwing | cannon | **66–467** / 51–65 | **81–467** / 66–80 | **96–467** / 81–95 |
| 02 Keelwing | missile | **53–486** / 41–52 | **65–497** / 53–64 | **76–509** / 65–75 |
| 02 Keelwing | bullet | **119–515** / 89–118 | **148–515** / 119–147 | **178–515** / 148–177 |
| 02 Keelwing | lance | **113–536** / 91–112 | **135–536** / 113–134 | **157–536** / 135–156 |
| 02 Keelwing | laser | **186–515** / 138–185 | **234–515** / 186–233 | **282–515** / 234–281 |
| 05 Silk Knife | cannon | **66–407** / 50–65 | **81–407** / 66–80 | **96–407** / 81–95 |
| 05 Silk Knife | missile | **53–485** / 41–52 | **64–497** / 53–63 | **76–508** / 64–75 |
| 05 Silk Knife | bullet | **118–514** / 89–117 | **148–514** / 118–147 | **177–514** / 148–176 |
| 05 Silk Knife | lance | **108–531** / 86–107 | **130–531** / 108–129 | **153–531** / 130–152 |
| 05 Silk Knife | laser | **186–514** / 138–185 | **234–514** / 186–233 | **282–514** / 234–281 |
| 10 Shearwater | cannon | **67–406** / 52–66 | **82–406** / 67–81 | **97–406** / 82–96 |
| 10 Shearwater | missile | **54–486** / 42–53 | **65–498** / 54–64 | **77–509** / 65–76 |
| 10 Shearwater | bullet | **120–515** / 90–119 | **149–515** / 120–148 | **179–515** / 149–178 |
| 10 Shearwater | lance | **110–533** / 88–109 | **132–533** / 110–131 | **155–533** / 132–154 |
| 10 Shearwater | laser | **187–515** / 139–186 | **235–515** / 187–234 | **284–515** / 235–283 |
| 24 Secondhand Ghost | cannon | **66–411** / 51–65 | **82–411** / 66–81 | **97–411** / 82–96 |
| 24 Secondhand Ghost | missile | **54–486** / 42–53 | **65–498** / 54–64 | **77–509** / 65–76 |
| 24 Secondhand Ghost | bullet | **119–515** / 90–118 | **149–515** / 119–148 | **178–515** / 149–177 |
| 24 Secondhand Ghost | lance | **109–531** / 86–108 | **131–531** / 109–130 | **153–531** / 131–152 |
| 24 Secondhand Ghost | laser | **187–515** / 139–186 | **235–515** / 187–234 | **283–515** / 235–282 |

## Time available

Unscreened **launch-to-hit ms**, rounded from actual fixed steps across hulls and phases. Not centre distance divided by speed. Launch time is **not** visible to the player. The command must reach the host before the damaging step.

| Round | m/s | 40 m | 100 m | 150 m | 300 m | 510 m |
|---|---|---|---|---|---|---|
| cannon | 151 | 200–233 | 600 | 933 | 1933 | miss |
| missile | 116 | 267 | 800 | 1200–1233 | 2500–2533 | 4333–4367 |
| bullet | 295 | 100–133 | 333 | 500 | 1000 | 1733 |
| lance | 222 | 67 | 333 | 567 | 1233 | 2167–2200 |
| laser | 480 | 67 | 200 | 300 | 633 | 1067 |

**Time to press L after the first projected cue** at 200 ms RTT, allowing for the return queue. Latest whole 10 ms delay that works on all hulls in all sampled alignments. “—” means no common delay, not necessarily no favourable phase.

| Round | 100 m | 150 m | 200 m | 300 m |
|---|---|---|---|---|
| cannon | 260 | 590 | 920 | 1590 |
| missile | 460 | 860 | 1290 | 2160 |
| bullet | — | 160 | 320 | 660 |
| lance | — | 220 | 420 | 890 |
| laser | — | — | 60 | 290 |

**How much does recognition time change this?** All-hull first-cue ranges, 200 ms RTT, 60 Hz. These are explicit response budgets, not population estimates.

| Incoming | 200 ms | 250 ms | 350 ms | 500 ms |
|---|---|---|---|---|
| cannon | 92–406 | 97–406 | 112–406 | 137–406 |
| missile | 73–504 | 77–508 | 89–514 | 108–514 |
| bullet | 169–514 | 179–514 | 208–514 | 257–514 |
| lance | 150–531 | 157–531 | 180–531 | 216–531 |
| laser | 268–514 | 284–514 | 332–514 | 412–514 |

## Reality check · fresh Raid, stationary captain

The first raider fires **during** the watch step, unlike the between-step range trials. Its first packet already includes one movement step. The unaltered Raid guest was on watch before launch. All first shots below were repeaters and hit without L. At 200 ms RTT the 250 ms tap lands on the last safe step in the slower alignment. Waiting for packet two loses the shot.

| Watch ← rival | m | First packet (tick) | ms left at snapshot | 0 ms: first / second | 100 ms: first / second | 200 ms: first / second |
|---|---|---|---|---|---|---|
| 02 ← 05 | 161.38 | 660 | 500 | save / save | save / save | save / hit |
| 05 ← 10 | 161.58 | 660 | 500 | save / save | save / save | save / hit |
| 10 ← 24 | 161.2 | 660 | 500 | save / save | save / save | save / hit |
| 24 ← 02 | 161.27 | 660 | 500 | save / save | save / save | save / hit |

## Suggested lookout prompt

> **L** screen incoming fire · **Space** shoot ship (<110 m) · **F** mark · **K** check screen. Close volley? Screen early. Long missile? Let it close.

## What was measured

- 30,060 independent inputs: four same-design pairs, five weapons, each whole metre from 40–540, three packet phases. 27,673 unprotected hits, 1,088 misses and 1,299 launch refusals. Never count a miss as an interception. 276 peer command replays checked boundary successes and failures, plus 36 fresh Raid runs.
- Shared 30 Hz rules and real compressed 10 Hz peer packets, plus the Flight lookout camera and Salvos geometry on CPU. A cue is a projected flash or round core in the locked 16:9 view, not access to the target ID or launch timestamp. The second-packet variant requires a projected head in both snapshots. No occlusion, brightness, player recognition, device latency or network jitter was measured.
- A nominal unstalled Flight bridge flushes the snapshot next pump, the peer polls and presents it, the player responds, and the next control is polled before the host step. At 250 ms / 60 Hz the host processes L after 8–11 steps at 0 ms, 11–14 steps at 100 ms, 14–17 steps at 200 ms since the range launch. Stalls and competing traffic fall outside this schedule. This is not a local-host or native player measurement.
- Range setup: stationary broadside targets, stock Port 3 or bow-on helm lance, hull lock, zero trim, no mark, one weather window. Other headings, mounts, relative motion, zones and wind can move both edges. Round thresholds away from danger rather than playing to the metre.

See [method and reproduction](../../Tests/FireWindow/README.md), [all range bands](ranges.csv), [cue-to-key budgets](budgets.csv), [pump times](queue.csv), [command receipts](replays.json), [Raid](raid.json) and [per-shot records](shots.csv.gz).
