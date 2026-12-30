# Circuit balance · offline shared C# rules

[Method and replay](../../Tests/CircuitBalance/README.md) · [Laps](laps.csv) · [Hunter results](hunts.csv) · [1 Hz traces](encounters.csv) · [Source hashes](inputs.sha256)

## Powered laps · elapsed seconds from rest

Clean manual medians over three weather frames. Each cell is **downwind / upwind**. Spawn is a separate stock frame-zero control.

|Hull|Spawn|Weave|95 m|285 m|625 m|
|---|---:|---:|---:|---:|---:|
|02 Keelwing|161.3|0|137.1 / 172.4|162.0 / 201.8|205.2 / 257.8|
| | |3|115.3 / 144.9|137.1 / 172.2|173.8 / 217.1|
|05 Silk Knife|148.6|0|126.2 / 158.1|147.8 / 186.6|186.8 / 235.8|
| | |3|104.7 / 133.4|126.1 / 158.0|160.1 / 199.5|
|10 Shearwater|185.3|0|159.1 / 198.3|185.5 / 234.2|237.1 / 296.7|
| | |3|134.9 / 169.3|159.0 / 198.1|201.1 / 252.7|
|24 Secondhand Ghost|171.0|0|146.6 / 185.4|173.1 / 216.2|220.3 / 276.4|
| | |3|125.1 / 156.6|146.5 / 185.3|185.4 / 234.0|

All orientations, including matched polar starts. Chart rows use the pilot to follow six actual belt selections, changing altitude. The finish requires one full signed revolution; timers continue beyond 300 s.

|Route|Fore curtain|Weave|Range (s)|In 120–300 s|Short|Long|
|---|---|---|---:|---:|---:|---:|
|Helm|Intact|0|125.7–297.1|144/144|0|0|
|Helm|Intact|1–3|104.5–280.8|417/432|15|0|
|Helm|One hit, watch on|0|130.1–301.6|141/144|0|3|
|Helm|One hit, watch on|1–3|109.1–284.2|426/432|6|0|
|Helm|One hit, watch off|0|160.9–379.4|117/144|0|27|
|Helm|One hit, watch off|1–3|136.3–358.9|399/432|0|33|
|Helm|Two hits, same wing, watch off|0|216.0–512.1|51/144|0|93|
|Helm|Two hits, same wing, watch off|1–3|181.5–483.4|234/432|0|198|
|Chart|Intact|0|147.5–234.6|24/24|0|0|
|Chart|Intact|1–3|125.4–220.8|72/72|0|0|
|Chart|One hit, watch on|0|151.9–239.2|24/24|0|0|
|Chart|One hit, watch on|1–3|129.2–224.8|72/72|0|0|
|Chart|One hit, watch off|0|185.6–298.7|24/24|0|0|
|Chart|One hit, watch off|1–3|159.2–282.3|72/72|0|0|
|Chart|Two hits, same wing, watch off|0|251.8–402.9|9/24|0|15|
|Chart|Two hits, same wing, watch off|1–3|214.3–379.7|44/72|0|28|

The default watch completed one-hit repairs in 19.4–20.2 s. Maximum finish offsets: helm 1.99 m, chart 21.15 m.

**Why not divide circumference by speed?** On the intact helm grid:

- Nominal fitted cruise: median absolute error 9.3 s, worst 34.2 s; 15/576 wrong in/out classifications.
- Distance in second six: median absolute error 13.1 s, worst 40.9 s; 20/576 wrong in/out classifications.
- On the same polar heading, opening six-second wind projection ranged from -0.96–0.96; whole-lap means were -0.20–0.03. Direction and phase are not interchangeable.

## From beyond the horizon to an accepted shot

400 five-minute simulations, 832 scored hunter tracks. All rivals were initially valid chart destinations but occluded. Once per second, try focus and a ready hull-aimed lance on an isolated copy. A **window** is a continuous run of accepted samples. These are opportunities, not hits, reload-limited volleys or independent players in a live survey.

|Policy|Hunters|Ever focus|Ever launch|By 60 s|Within 200 m|Median first shot¹|Time fireable|Windows / hunter|Median window²|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
|Duel|64|64|64|64|64|25.5 s|91.8%|1.00|275.5 s|
|Chase|64|61|10|0|5|245.5 s|3.5%|0.16|55.5 s|
|Cutoff|64|64|64|57|53|53.5 s|11.8%|3.23|11.0 s|
|Reverse30|64|64|64|0|37|87.5 s|10.5%|2.92|11.0 s|
|Ring|192|192|192|0|192|98.0 s|63.6%|1.00|203.0 s|
|Ring · any|192|192|192|0|—|97.5 s|64.5%|1.00|203.5 s|
|Pairs|192|192|192|192|192|18.5 s|94.1%|1.00|282.5 s|
|Pairs · any|192|192|192|192|—|18.5 s|94.1%|1.00|282.5 s|
|Pass|192|192|192|192|156|18.5 s|12.8%|3.67|11.0 s|
|Pass · any|192|192|192|192|—|18.5 s|24.8%|6.52|11.0 s|

¹ Successful tracks only. Misses remain in the counts and time denominators. ² Sampled duration, clipped at five minutes. Paired pilots can hold a single long standoff; passing crews have repeated brief opportunities. “Any” is the union of rival windows, not a sum of opponent-seconds.

Two-captain trials score the hunter only. Duel = both plot each other; Chase = plot a full-throttle runner; Cutoff = opposite-heading pass from the start; Reverse30 = break the same chase after 30 s with W+D through a half-turn. Four-captain trials score everyone: Ring = plot the next ship; Pairs = reciprocal courses; Pass = cross in opposing directions.

Matched half-turn: 54/54 otherwise dry chases acquired a shot; 0/10 previously successful chases lost all opportunities.
