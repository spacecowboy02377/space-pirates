# Flight bridge: solo recovery and WebSocket handoff

**Result:** 67 passing checks across the eight final traces below, no failures or incomplete runs. The existing [TradeAudit](TradeAudit.txt) passed 34/34 and [VoyageFile](VoyageFile.txt) passed all six groups. Release builds with and without DIRECT compiled. This is a private Windows .NET Flight test, not a Unity build or distribution test.

## What changed

- Solo reserves `Captain-XX.json.lock` with exclusive Windows sharing before inspecting `Captain-XX.json`. The handle lasts through the final docked save and is released on stop, switching voyages, failed start, disconnect or process termination. Pausing does not release it. The other tab stays at the menu with a versioned `status`, e.g. “Solo design 05 is already in use. Leave the other voyage or choose another ship.”
- `VoyageFile.TryRead` and `TryCommit` validate the existing unwrapped `Codec`/`Ledger` fields, design and ranges. The first unchanged dock preserves legacy bytes and seeds a missing or damaged fallback; repeated identical saves do not discard the prior distinct dock. Recovery sets the in-game `notice` and nonzero `signal` because the initial HUD reset would discard an ordinary first-frame status. `fresh` cannot bypass a lease or an unreadable slot. Only absence of both copies is a new save. Before writing changed state the bridge checks for externally replaced or unrecoverable files and reports a failed write rather than blindly replacing them.
- The endpoint reserves an eight-client slot before the upgrade, allowing up to 150 ms for an immediately preceding disconnect. An orderly close drains queued commands and releases the lease before echoing the peer's close status and reason. A killed process still correctly produces 1006.
- TradeAudit's offline fixture now stops its bridges before removing their folders. Mid-voyage reloads open a byte-for-byte copy of the committed primary in their own slot, so a stop cannot conceal a missed dock write. The last reload still uses the original folder. Pre-dock checks permit only an empty live lease and require an empty folder after release.

## Before and after

The private **red** publish was built from the unmodified bridge before production edits. Both same-design overwrites survived a forced process restart: a fresh 05 lost the suit and reverted to 250 credits on the other tab's dock; an existing 10 was left with only a cutlass and 150 credits. The fixed player kept the suit and 165 credits in both cases. The original full recovery suite went from four failures to zero. Links below identify exact builds, not intermediate runs.

| Check | Before | Final result |
|---|---|---|
| Two stale writers, forced restart, 1000/1001, slot churn | [7 failures](red-repro-20261229T084053.794896Z/report.json) | [9 passed](green-repro-20261229T085813.066163Z/report.json) |
| Original recovery suite, including two live process kills, 84 unbanked ore reset and 424-credit payout exactly once | [4 failures](red-recovery-20261229T084101.143780Z/report.json) | [14 passed](green-recovery-20261229T085754.685350Z/report.json) |
| Eight simultaneous starts, cross-process refusal, other designs, pause, switch, stop and kill/reacquire | [8 owners admitted](red-leases-20261229T084401.544185Z/report.json) | [7 passed](green-leases-20261229T085810.600584Z/report.json) |
| First/rotated backup; forced restart; truncated, missing, wrong hull, incomplete, invalid UTF-8, invalid tier and null primaries; broken backup, both copies unusable, ignored temp | [20 failures](red-storage-20261229T084656.377256Z/report.json) | [21 passed](green-storage-20261229T085755.025501Z/report.json) |
| Real Windows replacement denial, retry and live disk damage/restore | [Intermediate guard regression](green-io-20261229T085628.835856Z/report.json) | [5 passed](green-io-20261229T085704.513460Z/report.json) |
| Concurrent upgrades, close reasons, buying immediately before close, unmodified `Tests/Flight/loopback.py` | [16/16 admitted, all 1006](red-transport-20261229T085334.877686Z/report.json) | [4 passed, 8/16 admitted](green-transport-20261229T085759.027942Z/report.json) |
| Multiplayer on the occupied design; independent cutlass purchase, both solo files unchanged, First Watch only in solo | — | [4 passed](green-multiplayer-20261229T085802.421498Z/report.json) |
| Killed pre-fix player → original 05 suit loaded by new player → suit and cutlass, 65 credits, exact prior bytes kept | — | [3 passed](green-upgrade-20261229T085855.941486Z/report.json) |

The final traces use `SolarCutthroats.dll` SHA-256 `1e427475f5e649c025b482a94bbd935719896f5d8a40e3e6b13fd740f90da12b`; red is `fab466030a033fabfacb4faa74efd15868cda335c667349d6a8fbacf1a63b9ef`. Every logged child has a matching exit; no `.lock` was left. Child exit 1 is the runner's explicit TerminateProcess, not the suite exit status. The damaged files, orphan temp and player traces are disposable QA fixtures, not player saves.

## Re-run from `D:/space pirates` (Git Bash)

Use the installed SDK, local package cache, Node modules and Python 3.11+ with websockets 15. The HTTP fixture only needs the source index and locally bundled JS, not any shipped client folder. Do not replace the retained `red` baseline.

```bash
qa='D:/space pirates/Evidence/BridgeFix'
mkdir -p "$qa/local" "$qa/Flight"
cp Playtest/src/index.html "$qa/Flight/"
node -e "require('./Playtest/node_modules/esbuild').buildSync({entryPoints:['Playtest/src/flight.js','Playtest/src/pcm.js'],bundle:true,format:'esm',platform:'browser',target:'chrome110',minify:true,outdir:'Evidence/BridgeFix/Flight',legalComments:'eof'})"
DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet publish Playtest/Host/Cutthroats.csproj --source "$qa/local" -p:NuGetAudit=false -c Release --artifacts-path "$qa/green-artifacts" -o "$qa/green"
for suite in repro recovery leases storage io transport multiplayer upgrade; do python -B Tests/BridgeFix/check.py "$suite" || exit 1; done
# Optional: reproduce the old failure; this command intentionally exits 1.
python -B Tests/BridgeFix/check.py repro --build red
```

Each run exclusively creates a new timestamped directory here, passes its own `--saves`, `--site`, `--no-browser`, `--port 0` and reads the actual address from the child's successful bind banner. The multiplayer fixture uses the published `Wire` and `GameSession` with an ephemeral IPv4 loopback listener in place of the production all-interface LAN bind. Only the real Flight **join** path was exercised over TCP; the LAN listener was intentionally not opened. Tests inspect protocol frames, not rendered pixels. No shipped executable, receipt folder, player endpoint or player save was used.
