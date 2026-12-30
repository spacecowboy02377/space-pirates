# WatchFix — offline shared-rule replay

From `D:/space pirates`, use the installed .NET 8 SDK selected by `Tests/WatchAudit/global.json` and Python:

```sh
python -B Tests/WatchFix/check.py                           # 720 current-rule cases
python -B Tests/WatchFix/check.py --rules                   # also run the 12 guard suites
python -B Tests/WatchFix/check.py pressure-walk drift-retask # optional filter
python -B Tests/WatchFix/verify.py                          # check saved evidence; no build
```

`check.py` compiles the working tree's Simulation and Session sources directly. No proposal or patch is applied to the game. It uses WatchAudit's cleared NuGet sources and creates temporary caches, intermediates and binaries in a private folder under `Evidence/WatchFix`. `--rules` runs unchanged prior tests, including HandoverFix's loopback peers and the life-support part of FrameTime via `Reach/Rules`. No editor, installed client, microphone or live save is required.

Two historical assumptions no longer hold:

- `check.py` copies *only the test helper* `FleetOrders.cs` to private output, replacing its single `Panel("appoint")` call with `Panel("appoint:"+captain.id+":"+rival.id)`. `Panel` still requires a visible row; the actual prize, selected hand and subsequent orders are checked. All original files remain intact.
- `FireOrders.cs` replaces `battery` with `hot-battery` over the same four hulls and crew sizes 3–12. Taking a seat does not clear the post's reload; fire must fail at frames 42 and 113 and succeed at 114. The remaining 648 audit cases keep their original assertions. The 32 extra cases use real fire, boarding and orders to exercise mixed ownership, two leaks, critical plating, covered and split drive loss, overlapping Standby, and retargeting after drift.

To refresh only the two **post-fix** recordings on a stable source tree, run separately:

```sh
python -B Tests/WatchFix/check.py --legacy --record  # intentionally exits 1 on stale expectations
python -B Tests/WatchFix/check.py --rules --record
python -B Tests/WatchFix/verify.py
```

`--legacy` runs all 688 old cases verbatim. The verifier rejects unrelated differences, missing rows, altered earlier passes, changes to original audit files, mismatched game inputs, and missing guards. `--record` requires byte-identical watch output from two processes; guard logs include wall times and are not compared bytewise. The before-run used the unmodified WatchAudit runner with only its output destination redirected before any game edits. Nothing here writes `Evidence/WatchAudit` or the saved `before` run. See `Evidence/WatchFix/REPORT.md` for results.
