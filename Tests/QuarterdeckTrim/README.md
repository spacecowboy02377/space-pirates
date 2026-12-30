# Quarterdeck trim · isolated evidence harness

From `D:/space pirates` run `python -B Tests/QuarterdeckTrim/verify.py proof` to re-check the retained A/B sources, patch, exports, snapshots, masks, frame hashes and cost arithmetic. `sha256sum -c Evidence/QuarterdeckTrim/SHA256SUMS` verifies the two scoped directories. These read-only checks do not depend on a live game or Editor.

For a new full run choose an unused label. Requires the local, matching 04.3 player and developer ZIPs, unmodified 04.3 Compartment, Fitout and reference assets, the local .NET SDK and managed Unity references, Playtest’s existing Node dependencies, Chrome and Python with Pillow. No install or server. The stage refuses to overwrite the original label or to silently mix revisions. The `apply` step applies only in the private `after` tree. Leave the shared project alone.

```bash
run=review01
python -B Tests/QuarterdeckTrim/lab.py "$run" apply &&
python -B Tests/QuarterdeckTrim/lab.py "$run" before --full &&
python -B Tests/QuarterdeckTrim/lab.py "$run" after --full &&
python -B Tests/QuarterdeckTrim/guard.py "$run" &&
python -B Tests/QuarterdeckTrim/lab.py "$run" check &&
node Tests/QuarterdeckTrim/shoot.mjs "$run" Frames &&
python -B Tests/QuarterdeckTrim/lab.py "$run" check &&
python -B Tests/QuarterdeckTrim/plates.py "$run" &&
python -B Tests/QuarterdeckTrim/verify.py "$run" --record &&
python -B Tests/QuarterdeckTrim/verify.py "$run"
```

The shooting entry bundles the pinned Flight modules in memory and feeds real `GameSession` snapshots to `Ocean` and `Readout`. Playwright blocks service workers and sockets, sets the context offline, fulfills only local allowlisted resources on a reserved `.invalid` origin, and closes Chrome. In each case it captures first, then measures the visible depth mask by omitting one gameplay indicator at a time with identical jitter. GPU queries follow the screenshots and swap only the seven static geometries in the same scene. Test noise against interleaved A/A; timing need not be conclusive.

During development the geometric tests rejected overlapping stock waterway skins, absent paired lines and missing backed quills. Fitout rejected one overlong tapered steam-line bound. Seated-tip and strap tests then rejected the protruding bow ends and four detached fittings; backing tests caught two floating insets and a proud strap. The packed candidate passed these gates. Unmodified StationArt has a separate pre-existing allocation failure: the harness records its actual nonzero exit and requires the same witness count, diagnostic and independently measured attribution from both arms. Other failures stop the run. See [results](../../Evidence/QuarterdeckTrim/RESULTS.md).

The retained `proof` omits bulk duplicate player assets, private build products and SDK scratch. Use a fresh label, not `proof`, for `lab.py` or `shoot.mjs`.
