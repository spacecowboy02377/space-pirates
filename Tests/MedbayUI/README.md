# MedbayUI — player recovery contracts

From the project root, with Python and the installed .NET 8 SDK:

```sh
python -B Tests/MedbayUI/run.py
python -B Tests/MedbayUI/run.py --crew 3 --case repair
python -B Tests/MedbayUI/run.py --stage-o
```

The first command tests current shared C# sources for every full human roster from 3 through 12. `--stage-o` references the archived Host DLL instead of compiling those sources. It never runs the Host entry point. The archive predates `Readout.recovering`; missing recovery flags and stale actions should fail. `--case` and `--crew` are independent filters. A nonzero exit means a failed contract, a setup/build error or inputs changing during the run. Fresh evidence directories hold `build.log`, `audit.log` and `inputs.sha256`; the isolated CLI home, compiler output and private package cache are temporary. No NuGet feeds, sockets, saves, Editor or shared build directories.

| Case | Player transition |
| --- | --- |
| `repair` | Entire crew runs out of suit air. The captain is last alive and dies during an actual keel deployment. After medbay the captain regains control, reclaims the socket and completes the repair. |
| `mutiny` | A human officer earns the helm by defeating the captain. The original player returns as a deckhand, cannot retake the helm and fires a working battery. |
| `terms` | A mate keeps surrendered terms live. The incapacitated captain cannot act until recovery, then claims the prize, appoints that mate and releases the new helm. |
| `last` | The captain dies as last boarder. Terms lapse without payment and a new crossing is possible after recovery. |
| `skiff` | The victor appoints someone else to the prize while the entire defeated crew awaits rescue. The same players return together on a new ship. |
| `capacity` | At the 12-hull cap the prize is reserved. A disconnected officer retains their original hand through rescue and resumes it. |
| `prize` | The captured hull sinks. Even when relaunch is ready the exiles cannot take it; the new captain can. The original crew still gets its skiff on time. |
| `wreck` | During medbay a loss supersedes the countdown. Relaunch is forbidden before the five-second gate and works afterward, even while down. |

The fixtures set initial gear, wallet, geometry and human berths; automated watch decisions are disabled. Injuries, countdowns, promotions and rescues use game rules rather than hand-assigned state. A persistent local presenter and a second presenter receiving in-memory snapshots exercise `View`, `Press` and session orders. World comparisons use public fields including host-only movement, reservation and rescue state. Refused raw orders may create a session notice, not a world mutation. The test also checks that blocked UI presses cannot change the selection or produce such a notice. A HUD sample is a view check, not necessarily a unique simulation tick; input totals count attempted requests, not unique actions. This is a CPU contract, not a rendering test.
