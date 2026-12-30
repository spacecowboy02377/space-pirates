# 98 · Correcting a BERTH number — private candidate

[Six-file unified diff](BerthRepair.patch) · [Exact tests](../../Tests/BerthRepair/README.md) · [Baseline](baseline.txt) · [Candidate](candidate.txt) · [Flight trace](candidate-browser.json)

**Recommend keeping the reservation, not offering a bypass.** Both clients reject blank, malformed and out-of-range IDs before starting, ignore hidden numbers and let the guest [correct a refusal](candidate-denial.jpg) immediately. Use the captain’s HUD number, not the design card.

**Reclaim:** [Entering #38](candidate-correction.jpg) restored P7: [“90 s hold: resumed #1 (Officer), not #38.”](candidate-returned.jpg) The message remains in [Esc](candidate-options.jpg) and covers [wreck recovery](candidate-wreck.jpg). Live and just-consumed ticket retries cannot fund a second hand.

**Fresh:** after 2,701 host ticks disconnected, the same tab [joined #38 as P9](candidate-fresh.jpg). No transfer. Rejoining and leaving restarts the hold.

**Keep the hand:** only for an eligible, unassigned prize, its grantor captain used Crew → Flag #38 → P5 Drift → Promote. Same hand, kit and 79 credits. No displacement of a serving captain.

27 managed, 23 browser and 81 existing checks passed. Exact apply/reverse/reapply verified. Unity compiled and exercised through managed controls, not launched. Nothing shipped.
