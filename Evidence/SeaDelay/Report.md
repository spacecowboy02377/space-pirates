# SeaDelay · player-facing session timing

**Recommend the private HUD/denial fix, not a longer shot-validity window.** Every settled cannon and lance fired once, but the unmodified guest advertised Ready too early on **205/240** presses (85.4%). At 200 ms RTT with jitter the officer’s cannon fired on the host in **99 / 123 ms** (p50 / p95); the shooter saw the reload and score in **254 / 321 ms**. The patch removes the misleading ready state, not the real delay. No shared game file was edited.

**For players:** after 4, use the actual **Starboard 1** room label and **Ready** together, not the early **Cannon** preview. Pressing on this cue worked **120/120** times. At 200 ms with jitter, pressing a fixed 150 or 200 ms after 4 worked **1/20** times at each gap. For repair, stay through the red installation cue and leave at the blue **Nanites · hands free** cue. Do not count three seconds from R.

[Reproduce](../../Tests/SeaDelay/README.md) · [stock log](baseline/SeaDelay.log) · [candidate log](private/SeaDelay.log) · [replay](replay/SeaDelay.log) · [all statistics and verification](verified.json) · [private patch](../../Tests/SeaDelay/candidate.patch)

## What the times mean

Each run used **120 complete voyages** (20 press phases per path), **840** separate fixed-gap 4 → Space trials, **120** separate on-cue trials, six reload/post-change tests and one short witness. The playing Silk Knife host accepted a remote Keelwing captain and then an officer joining that captain’s live ship ID. In separate quick tests the remote captain moved from helm to gun, where accidentally firing the old helm weapon would be especially bad. No invented state, weapon, breach or outcome was injected into the timing sessions.

Delays below are **milliseconds, p50 / p95**, nearest rank, unless labeled otherwise. Column headers are nominal RTT and **per-direction** packet variation: independent bounded integer draws, ordered per path with no loss. The clock runs at 30 ticks/s, regular snapshots every 3 ticks; 20 offsets span a 100 ms publication period. Rates describe this deterministic sample, not the prevalence among live players. The UI endpoint is the first `Instruments.View()` readout after processing the event; no client rendering, frame pacing, CPU stalls, startup, route negotiation or real transport are included. The study is offline, not an Internet benchmark.

## Joining, crew and controls

| Milestone | 60 ±8 | 120 ±15 | 200 ±25 |
|:---|---:|---:|---:|
| Captain: request → Accepted | 60 / 68 | 116 / 144 | 198 / 223 |
| Captain: request → playable | 61 / 70 | 126 / 144 | 204 / 227 |
| Officer: request → Accepted | 60 / 70 | 110 / 130 | 205 / 232 |
| Officer: request → playable | 67 / 71 | 120 / 135 | 213 / 232 |
| Officer request → captain’s J row (Officer, 160 HP) | 112 / 146 | 172 / 218 | 237 / 294 |
| Officer 1 → “Only the captain steers” | 57 / 65 | 114 / 135 | 200 / 232 |
| Captain 1 → host seats captain | 29 / 38 | 56 / 66 | 109 / 124 |
| Captain 1 → Helm and input enabled | 113 / 152 | 156 / 209 | 248 / 308 |
| W+D → first host throttle and yaw | 48.333 / 63.333 | 71.667 / 90 | 128.333 / 153.333 |
| W+D → first changed throttle, yaw and speed on guest | 117 / 157 | 168 / 195 | 249 / 310 |
| C → guest sees zero throttle | 110 / 153 | 167 / 225 | 243 / 284 |
| Officer 4 → confirmed Starboard 1 | 115 / 153 | 162 / 217 | 242 / 302 |

Admission sends an immediate welcome then a snapshot. The welcome alone never granted a playable HUD. The captain learns about the officer on a periodic snapshot; in 6/120 runs that row arrived even before the officer's playable view. The officer’s station menu did not offer the helm; 1 was denied on every voyage without a station revision change. The captain’s cabin-tagged input during takeover never steered. W+D was sampled at 0, 80 and 160 ms and released at 240 ms; throttle persists until C. A held Gunnery row across vacating and reclaiming exactly the same battery did not send a shot in any voyage.

## Firing and the score display

| Milestone | 60 ±8 | 120 ±15 | 200 ±25 |
|:---|---:|---:|---:|
| Cannon → host launch | 30 / 37 | 57 / 68 | 99 / 123 |
| Host launch → next broadcast, cannon | 41 / 85 | 44 / 92 | 51 / 94 |
| Cannon → shooter reload and Shots +1 | 99 / 140 | 155 / 203 | 254 / 321 |
| Cannon → crewmate receives launch | 105 / 145 | 162 / 216 | 253 / 306 |
| Cannon → shooter receives impact | 362 / 409 | 431 / 483 | 528 / 575 |
| Lance → host launch | 31 / 37 | 59 / 74 | 91 / 122 |
| Lance → shooter recharge and Shots +1 | 107 / 147 | 165 / 226 | 249 / 292 |
| Lance → crewmate receives launch | 100 / 150 | 174 / 206 | 255 / 302 |
| Lance → shooter receives impact | 304 / 352 | 361 / 409 | 439 / 509 |

The measured score displays are J → Crew and J → Voyage log (`You: Shots … · Robots …`), not a hypothetical global leaderboard. **All 240 personal shot counts first changed on the same snapshot as the shooter’s launch event**, never on keydown or impact. The crewmate did not inherit the shooter’s credit. The cannon cost one round, took a 108-tick post lock, and the lance spent charge rather than ammunition. The impact row measures this particular opening geometry, not a weapon’s universal flight time.

| Zero-jitter control, p50 / p95 / max (ms) | 60 ±0 | 120 ±0 | 200 ±0 |
|:---|---:|---:|---:|
| Officer playable | 60 / 60 / 60 | 120 / 120 / 120 | 200 / 200 / 200 |
| Helm / W+D / brake / Starboard 1 / launch confirmation¹ | 110 / 155 / 160 | 170 / 215 / 220 | 250 / 295 / 300 |
| R → hands free | 3710 / 3755 / 3760 | 3770 / 3815 / 3820 | 3850 / 3895 / 3900 |
| R → sealed | 18710 / 18755 / 18760 | 18770 / 18815 / 18820 | 18850 / 18895 / 18900 |

¹ Each listed zero-jitter action separately had the same phase-sweep distribution, for both launch types. One-way jitter raised periodic snapshot spacing from 100 ms fixed to p95 **112 / 121 / 134 ms** and maxima **116 / 130 / 150 ms** respectively. Main voyages accounted for 69,223 delivered snapshots (68,983 periodic), 68,743 measured periodic gaps, 2,400 upstream and 69,583 downstream messages; 138 delivery times were clamped to preserve ordering. No periodic update was skipped.

### Reproduction of the false-ready interval

See line 7 of [stock events](baseline/events.jsonl) and [private events](private/events.jsonl), tagged `witness`. Fixed 200 ms RTT: at **355 ms**, Space from snapshot f6 shows Pending. At **400 ms**, f9 generated before the command reached the host changes stock to **Lance Ready**. The host accepts once at **455 ms** (f13); even f12 arriving at **500 ms** is older. At **600 ms**, f15 finally shows **Lance 18.0 s** and Shots 1. The private build remains Pending on f9 and f12, and confirms on the identical f15. The longest measured early-ready interval on a settled shot was **284 ms** (jittered 200, phase 10, lance).

## 4 → Space: accepted first presses per 20 trials

The numeric columns are delays in ms from pressing 4, not suggested timing targets. The last column is a separate comparison pressing on the first confirmed Starboard 1 and Ready readout. **Both builds made exactly these same decisions.**

| RTT ± one-way spread | 0 | 50 | 100 | 150 | 200 | 250 | 350 | On actual cue |
|:---|---:|---:|---:|---:|---:|---:|---:|---:|
| 60 ±0 | 20 | 20 | 20 | 20 | 20 | 20 | 20 | 20 |
| 60 ±8 | 20 | 20 | 20 | 20 | 20 | 20 | 20 | 20 |
| 120 ±0 | 20 | 20 | 20 | 16 | 16 | 20 | 20 | 20 |
| 120 ±15 | 20 | 20 | 20 | 16 | 18 | 20 | 20 | 20 |
| 200 ±0 | 20 | 17 | 7 | 0 | 0 | 10 | 20 | 20 |
| 200 ±25 | 20 | 17 | 11 | 1 | 1 | 10 | 20 | 20 |

- Fixed offsets: **700/840** launched. Among those, **356/356** already-published claims worked. All **140** denials were conditional presses using the original claim’s frame, not an already confirmed mount. The host accepted all 48 presses aged exactly 9 ticks and refused all ages 10–16. No fallback lance, hidden debit or delayed automatic replay was observed. Same-instant 4 and Space can share a still-fresh stamp; waiting a little without a fresh claim can make the stamp too old. This explains why longer is not always safer.
- At jittered 200, the fresh cue arrived **250 / 296 ms** after 4 in these separate comparisons. Space on that cue was confirmed in another **242 / 305 ms**; the oldest cue-based shot was 7 ticks. Expiry feedback on the 60 denied fixed-gap trials took **199 / 230 ms** after Space. **Do not automatically resubmit a refused shot.** Of 140 explicit retries 500 ms after a refusal, one still arrived at age 10 (200 ±25, phase 95, gap 200); a manual press on the next frame arrived at age 6 and succeeded.

## R: route, deploy, release, seal

A real enemy lance created the breach while the repair watch was on standby. The officer started at a gun, pressed R, and returned to the gun at the first hands-free cue. These times include that route, not arbitrary walking distances.

| Milestone | 60 ±8 | 120 ±15 | 200 ±25 |
|:---|---:|---:|---:|
| Host breach → R hint | 68.333 / 102.667 | 92.333 / 134.667 | 136.333 / 177.667 |
| R → routing/deployment visible | 117 / 157 | 167 / 218 | 246 / 294 |
| R → Deploying tool | 708 / 763 | 769 / 801 | 827 / 894 |
| R → hands free and Robots +1 | 3704 / 3753 | 3771 / 3806 | 3834 / 3895 |
| R → leak cleared | 18709 / 18754 | 18768 / 18804 | 18821 / 18895 |
| Host robot starts → Robots +1 | 62.333 / 103.667 | 90.333 / 129.667 | 123.333 / 185.667 |
| Host deployment → captain H “Placing” | 61.333 / 101.667 | 88.333 / 140.667 | 122 / 159.667 |
| Host robot starts → captain H “Robot” | 63.333 / 102.667 | 84.333 / 134.667 | 120.333 / 177.667 |
| Host seal → captain H “Outer skin” | 66.333 / 94.667 | 79.333 / 131.667 | 118.333 / 186.667 |

| Displayed interval, min / max (ms) | 60 ±8 | 120 ±15 | 200 ±25 |
|:---|---:|---:|---:|
| Deploying tool → hands free | 2986 / 3011 | 2973 / 3027 | 2961 / 3036 |
| Hands free → leak cleared | 14988 / 15007 | 14977 / 15022 | 14959 / 15033 |

On **120/120** host timelines, installation took **90 ticks (3.000 s)** after arrival and filling another **450 ticks (15.000 s)**. Both UI intervals were exactly 3 s and 15 s without jitter. The robot score appeared on hands-free, not on completion, and only for the installer. The blue phase still leaked. An autonomous cabin seal stopped the leak but did not rebuild outer skin, restore hull or replace lost reserve air. At 200 ±25, the p95 from R was **3.895 s to leave** and **18.895 s to see the leak closed**. The measured delay is routing plus publication, not broken repair timers.

## Candidate and proof

| Readout problem | Stock | Private |
|:---|---:|---:|
| Ready before launch snapshot, settled seats | 205/240 | 0/240 |
| Ready before launch snapshot, accepted fixed gaps | 441/700 | 0/700 |
| Ready before launch snapshot, accepted on cue | 80/120 | 0/120 |
| Ready before expiry receipt, fixed gaps | 138/140 | 0/140 |
| Wrong aim/range explanation on initial expiry | 140/140 | 0/140 |
| Expiry-related message still set after eventual success | 140/140 | 0/140 |

`GameSession.ClientPacket` reset `WeaponPending` on every snapshot; a snapshot need not contain the host’s response. `Explain.Denied` then treated an expired gun stamp as an aiming problem. The [30-added/5-removed-line candidate](../../Tests/SeaDelay/candidate.patch) changes only private copies of `Session/GameSession.cs` and `Session/Explain.cs`:

1. Track a bounded display window for tagged fire/special, tied to ship, station revision, last observed frame at press, prior cooldown and outstanding press count. A previous timer is not a new launch. Never update the order’s stamp. A newer cooldown, invalid station/life, denial or elapsed display window releases the wait; a denied frame retains the existing rearm-on-next-snapshot behavior.
2. For tagged shot denials, use the existing v4 structured `Denied` / `Refusal` envelope instead of plain text, with the requested revision in `target`. No new message types, fields, versions or extra packets. The host distinguishes age expiry only when the original station still matches. The message becomes **“Shot expired • check the station and press again”** and is retired by a later launch for that actor and hull beyond the host’s event cursor. A real wrong arc keeps its real explanation.
3. Neither `World.Act` nor `StationCheck.Matches`, movement, rank, revision, weapon cost, damage or tick logic changes. No queue of actions, optimistic ammo, simulated confirmation or replay. The window controls the display only. These comparisons used like-for-like hosts and guests, not a mixed-build deployment.

[Verification](verified.json) compared **1,087 sessions, 17,661 trace entries and 4,261 delivered orders** per build. All recorded order fields, timing, dispositions, damage/repair milestones, score timing and shot ages matched after allowing only the display differences above. The two private runs reproduced all eight measured logs byte for byte. The stock timing test intentionally exits **1** for the defects; private and replay exit **0**. All source hashes were rechecked. Five unmodified in-memory guards passed in all three runs with identical output:

- [VersionGate](private/VersionGate.log): four passes, including v4 acceptance, previous/future version refusal and rejoin. The game also compiled under C# 9 for this check.
- [TriggerGuard](private/TriggerGuard.log): 40 passes; [AuthorityShift](private/AuthorityShift.log): eight; [MountLock](private/MountLock.log): 15; [StationRace](private/StationRace.log): 12/12, 42,353 checks.
- The dedicated timing edges also kept the first open tick available after a genuine denial, charged exactly once on a double tap, and removed false Ready when two presses straddled a reload or a denial arrived from a different station at 120/200 ms.

**Handoff:** review the two-file patch against the shared Session source before integrating. Keep the nine-tick bound and the 3 s + 15 s repair split. Do not treat the private evidence as a shipped game change. The measurement intentionally excludes sockets, external services, audio or input hardware, save I/O, Editor, renderer and live-link behavior.
