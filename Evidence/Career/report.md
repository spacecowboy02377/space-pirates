# Solo progression · Stage-K · test 35

**All seven upgrades maxed in 3:50 (230.242 s).** Silk Knife 05, Cove at the helm, three hired hands. Seven paid jobs and 19 purchases. Started with 250 cr, earned 2,192 (967 cargo + 1,225 bonuses), spent 2,300, reloaded with 142. No affordable upgrade was blocked. One contract can strand a Free sail player; see below.

## What it took

| Job | Payment per run | Actual seconds per trip | Total credits | Trace lines (receipts) |
|---|---:|---:|---:|---|
| Iron run | 84 + 175 | 17.57, 27.57, 19.43 | 777 | 64, 151, 238 |
| Gold run | 185 + 175 | 34.13, 36.63, 34.17 | 1,080 | 113, 199, 294 |
| Take a prize | 160 + 175 | 37.73 | 335 | 379 |

Total trip time 207.23 s, including 27.80 s inside docking range waiting for the combat lock after the capture. The remaining ~23.0 s included shopping and switching modes. The six ore trips were one continuous Free sail: no restarting to refresh deposits. These are scripted, real-time Bridge timings, not a new player’s learning time.

| Vendor | Items at full level | Cost |
|---|---|---:|
| Shipwright | Keel crawlway 155, hull plating 3 × 110, foil weave 3 × 135, coils 3 × 165 | 1,385 |
| Armourer | Pressure suit 3 × 85, arc cutlass 3 × 100, officer sidearm 3 × 120 | 915 |

Only the crawlway caps at one. After the first 220 cr, the 30 cr balance correctly disabled further refits; the second port visit unlocked more weave. All prices matched the wallet debits. See [cashflow.csv](stage-k/cashflow.csv) for each purchase and payment.

## What survived a restart

- After the last Gold run, the captain signed Take a prize. Both Free sail and Raid loaded the same pending job, 82 cr and fitted equipment (trace lines 336, 355). A storm lance hit to the ion drive opened the boarding window. One sidearm shot and two cutlass strikes brought the captain down (lines 364–368). Accepting the crew secured the prize (line 372); docking paid it.
- On another cold start, 05 kept all seven fitted items, the 45 s suit and 142 cr. The contract had cleared, no cargo carried over, and docking again paid nothing. The HUD showed disabled Fitted rows for all seven (lines 411, 422).
- Secondhand Ghost 24 remained at 250 cr, no contract and stock gear. Both primary and backup bytes and write times matched the control baseline (lines 8, 446).

## One progression trap

The Free sail factor lets you sign Take a prize with no rivals. Even after relaunch, there is no switch to ore (line 351). Leave and choose Raid on the **same hull**. The [focused repro and suggested fix](factor/issue.md) cover this separately. No shared implementation changed.

## Evidence

[Full trace](stage-k/trace.jsonl) · [Summary](stage-k/summary.json) · [Reproduction](../../Tests/Career/README.md). 335 outbound UI messages through the actual Bridge across three Stage-K executable launches at 127.0.0.1:39465. Line references above use the full trace. Only disposable port saves were used. The read-only verifier independently reconstructed all 26 transactions. No GPU, browser or Unity validation.
