# LongWire 34 | Measurements

150 host/peer runs; 46,352 packets; 44,102 snapshots compared; 800 remote shots confirmed; 200 expected refusals.

Milliseconds unless noted. One no-jitter control, eight seeds per delayed RTT. Maxima across seeds except where marked. Matched holds are separate trials, not included in steady timings. See [method and reproduction](Report.md).

## Joining, delivery and control

| RTT | One-way jitter ± | Join → world | Frame gap | Gap with hold | Post-hold lookout |
| --- | --- | --- | --- | --- | --- |
| 0 | 0 | 0 | 100 | 1100 | 100 |
| 60 | 12 | 66 | 121 | 1074 | 150 |
| 140 | 24 | 153 | 139 | 1037 | 183.333 |
| 300 | 50 | 325 | 181 | 1058 | 383.333 |

## Root position at 60 Hz

Worst per-seed nearest-rank p95, t = [3,12) s. Error = distance from the current authoritative position; step = movement per display sample. U = Unity model, F = Flight Test model.

| RTT | Snapshot age | Raw error m | U error m | F error m | Raw step m | U step m | F step m |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | 83.333 | 3.678 | 4.668 | 1.732 | 5.515 | 1.904 | 0.947 |
| 60 | 116.667 | 5.738 | 7.179 | 3.746 | 5.515 | 1.914 | 1.049 |
| 140 | 166.667 | 9.19 | 9.87 | 6.264 | 5.515 | 1.948 | 1.17 |
| 300 | 266.667 | 14.042 | 14.785 | 11.271 | 5.515 | 2.004 | 1.402 |

### One-second hold during full sail

Release step in metres; settle = time from release until within 0.10 m of the matched uninterrupted display for the rest of the window. C = test-only capped Unity correction.

| RTT | Peak age | U snaps (count) | U step | F step | C step | U settle | F settle | C settle |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | 1083.333 | 1 | 60.664 | 19.593 | 2 | 183.333 | 233.333 | 850 |
| 60 | 1083.333 | 8 | 55.15 | 17.653 | 2 | 150 | 250 | 816.667 |
| 140 | 1083.333 | 8 | 55.15 | 17.653 | 2 | 183.333 | 266.667 | 800 |
| 300 | 1183.333 | 8 | 55.143 | 17.652 | 2 | 350 | 366.667 | 833.333 |

## Remote repeater, clean link

Shot timings pooled across seeds, nearest-rank p95. Press → host commit → first matching snapshot → 60 Hz sample. Impact includes interceptions. “Ready” counts the apparent ready state on the refused 200 ms retry. Stale = sampled ready time with Reloading still set, before the next trigger.

| RTT | Shots | Host p95 | Wire p95 | Seen median | Seen p95 | Seen max | Impact seen p95 | Ready on retry | Stale |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | 8 | 0 | 100 | 58.3 | 100 | 100 | 216.667 | 0/1 | 366.667 |
| 60 | 64 | 38 | 152.667 | 116.7 | 166.667 | 183.333 | 283.333 | 0/8 | 333.333 |
| 140 | 64 | 85 | 229.667 | 200.0 | 233.333 | 250 | 383.333 | 8/8 | 316.667 |
| 300 | 64 | 182 | 408 | 366.7 | 416.667 | 433.333 | 550 | 8/8 | 150 |

### One-second hold on shot 4

The hold either catches the outbound trigger or catches confirmation after host acceptance. Age and live bolt count are at the first visible confirmation of the second case. Shot 5 is the next fresh trigger after the outbound hold.

| RTT | Trigger held | ACK held | Min age ticks | Live bolts | Shot 5 seen |
| --- | --- | --- | --- | --- | --- |
| 0 | 600 | 1100 | 33 | 0 | 16.667 |
| 60 | 650 | 1100 | 29 | 0 | 166.667 |
| 140 | 683.333 | 1100 | 28 | 0 | 216.667 |
| 300 | 783.333 | 1200 | 25 | 0 | 400 |

## Remote cabin repair

Worst times, including auto-walk. Handoff and seal lag measure host transition → visible transition. Last column only: a hold spans handoff.

| RTT | Hit → HUD | Press → route | Press → deploy | Handoff lag | Seal lag | Press → seal | Held handoff lag |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | 66.667 | 50 | 450 | 0 | 0 | 18450 | 500 |
| 60 | 116.667 | 100 | 600 | 116.667 | 116.667 | 18600 | 466.667 |
| 140 | 166.667 | 250 | 650 | 116.667 | 133.333 | 18650 | 433.333 |
| 300 | 266.667 | 433.333 | 833.333 | 233.333 | 233.333 | 18850 | 366.667 |

Raw evidence: [all profiles and per-shot observations](results.json) · [60 Hz recovery trace, seed 34](recovery-seed34.csv).
