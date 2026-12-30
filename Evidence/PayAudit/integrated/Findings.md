# PayAudit 127 — deferred service and itemised receipts

**The treasury held the entire payout correctly. The Voyage log lost the visit or its cargo breakdown.** The production change is confined to `Unity/Assets/Scripts/Session/ShipLog.cs`. It consumes the existing `World.ServiceOnly` signal; it neither predicts settlement from the local wallet nor changes docking, repairs, contracts, rewards or upgrade permissions.

## Matched results

Both columns used the integrated shared service/UI sources, the same orders and the same updated tests. Only `ShipLog.cs` differed: the original was compiled in a private copy, the fix in the real tree. Both builds used .NET SDK 8.0.408, Release, with package sources cleared. See `inputs.txt` for hashes.

| Check | Original ledger | Integrated ledger |
|---|---:|---:|
| PayAudit, strict | 32/35 | 35/35 |
| PortService, authority only | 43/43 | 43/43 |
| PortService including UI | 46/47 | 47/47 |
| ShipLog / Receipts | 11/11 · 15/15 | 11/11 · 15/15 |
| TradeAudit, excluding both persistence cases | 32/32 | 32/32 |
| ClearSignal, live checks only | 20/20 | 20/20 |

The stock PayAudit default run and strict run produced identical output. All 32 pre-existing PayAudit cases had identical output across the matched ledger pair. PortService's only difference was the sparse service-only receipt. The other suites' outputs matched. The earlier Trade UI failures and a stale ClearSignal stall label were resolved separately in the shared tree; these figures use those real files, not a private UI patch.

## What changed on the same snapshots

| Case | Original reading | Corrected reading and eventual settlement |
|---|---|---|
| `dock` | A peer that missed the docked frame showed one service instead of two. A viewer that saw docking still lacked the no-payout line. | Retained the 84 cr sale and 28 cr share, counted the deferred visit, kept 185 gold and all three contracts. After the last buyer spent 85 cr, the sale split 62/62/61 plus 175 per signer. Empty redock paid zero. |
| `theft` | Capture and deferred dock in one panel refresh: “loot not itemised”. | 84 mined iron + 105 prize + 45 bounty stayed in the hold (234); wallets unchanged until retry, then 78/78/78. Rescued miner kept 250. |
| `betrayal` | Same missing itemisation on recapture. | The initial acceptance added 105 once. After appointment and desertion, only the new 84 iron transferred. No second prize or bounty; one claim, 189 banked as 63/63/63. Rescued miner kept 250. |

`same-snapshots.txt` is an additional private side-by-side trace: the original and integrated classes (renamed only) received the same `Observe` calls. The probe checked the delivery/pay line for equality, printed distinct row differences and ran the normal assertions against the new log. Host observation and less frequent panel refreshes can differ at the same tick. The only seeded boundary in the new fixtures was the last buyer's wallet; cargo, contracts, promotions, betrayal, denials, purchases and banking came through gameplay commands and in-memory host/peer snapshots.

A deferred visit now counts once without consuming a sale rate or clearing hold provenance. This matters in both orders: sale then deferral and deferral then purchase then sale. The earlier PortService preview's one-line ledger change treated both as settlement receipts and lost the provable crew split. The new code uses the same settlement decision for capture attribution and payment, retaining the conservative fallback for a missing receipt. No simulated credit transfer was changed.

## Original failure reproduction

`reproduced.txt` is the untouched real-tree run: **26/32**, including all five exact failures in `Evidence/PortService/PayAudit-failed.txt` (27/32), plus `posts`. A private replay of the original tests with the later shared UI reproduced the same six messages. These were setup failures before payout, not evidence that the treasury had withheld a valid reward:

- `rotation`: after a rejected shot, a same-tick cabin press carried an obsolete predicted station revision. Use a direct session room order for the wire stress case and check the actual exit. `relay` still exercises the normal panel across snapshots; strict checks still require one shot per mount.
- `posts`: focus was requested from a gun, not the helm. Issue and release the orders at the helm, returning to Port 1 before firing. The original 8-gun/4-lookout allocation and ammunition assertions remain.
- `raid3/4/6/12`: passive boarding left the healthy captain at 240 HP and the boarder down. Two timed cutlass strikes prompt surrender inside the original 240-tick limit. Each run still banked 55 + 105 + 45 once, with the original contract and purchase checks.

A newer empty notice clears an old refusal; it is not a second denial. The existing host predicate and guest `Denied` packet check were kept. `diagnostics.txt` contains selected setup traces, the earlier preview hunk in isolation and the intermediate capture failure. `ledger-before.txt` and `ledger-after.txt` are the strict runs (line endings normalized; private control path abbreviated). `controls.txt` contains both PortService UI runs and unchanged supporting results once each.

## Recheck without replacing the historical captures

From the project root, use the stock runner with only its output root redirected to a new private scratch directory. For example, in Git Bash with `PAY_SCRATCH` set to a fresh native Windows directory:

```bash
PYTHONIOENCODING=utf-8 DOTNET_PROCESSOR_COUNT=2 python -B -c 'import os,runpy,sys; from pathlib import Path; run=runpy.run_path("Tests/PayAudit/run.py")["run"]; run.__globals__["OUT"]=Path(os.environ["PAY_SCRATCH"]); sys.exit(run(sys.argv[1:]))' --strict dock theft betrayal
```

Use `--strict` alone for all cases, or omit arguments for the default run. No editor, sockets, player saves, global builds or installs are required. The original PayAudit and PortService captures have not been replaced.
