# Check-D · solo recovery · 20261229T075942.576497Z

From `D:/space pirates`, run separately:

```text
python -B Tests/Recovery/recovery.py
node --experimental-vm-modules Playtest/qa/recovery.mjs
```

[Player trace](20261229T075942.576497Z/report.json) (exit 1; completed, four failing checks). [Controller replay](20261229T075942.576497Z/controller.json) uses the captured frame without WebGL. Held movement cleared. Restart retained suit, crawlway, credits and accepted contract, not 84 cargo, completion, position or flare use. Docking first restored 424 credits.

- **Data loss:** Two same-design tabs. After A buys a suit (165 credits), B docking a fresh hull 05 restores stock/250; B buying a cutlass on existing hull 10 leaves only cutlass/150. Both persisted. Lease each save per design through disconnect; `Bridge.cs:53–59` compares only local state.
- **Transport:** `Bridge.cs:43` drops close 1000 without acknowledgement (1006). Reply before disposal. At capacity, 2/6 resets needed one retry after 403; all slots recovered. `flight.js:47` disables launch; offer reload rather than requiring PLAY.cmd.
