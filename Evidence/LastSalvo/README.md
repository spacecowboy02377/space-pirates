# The Last Salvo · Shearwater 10 vs Secondhand Ghost 24

[Watch the raid](take-10-enbi0t0a/Last-Salvo.mp4) · [See the tear and split at 1:1](take-10-enbi0t0a/Damage.png) · [12-frame contact sheet](take-10-enbi0t0a/Contact.jpg)

**27.382 seconds, 1920 × 1080, silent H.264.** A continuous Solo Raid from [Flight 04.2](../Release042/RESULTS.md), not a Unity HDRP render. Timed keyboard and mouse inputs in a fresh game, Cinema quality, sound off and HUD hidden with F2. These are the player's normal cameras. No modified game, edited world state, cutaways, inserted imagery, speed changes, interpolated frames or overdub.

**What to watch.** Times are approximate: the table follows the first observation in the local player stream; the contact sheet prints actual presentation timestamps. The gunner and helm shots are one game, not two cameras composited together.

| Time | What happened |
|---|---|
| 0:01.87 | The captain's violet Storm lance opens the Ghost's hull. Hull drops from 100 to 58. The lance does not use the gun magazine. |
| 0:02.44 → 0:05.44 | A defending hand sets a robot on the breach. The captain closes from 161 m to a closest approach of 67.2 m, brakes and turns to bring the starboard battery to bear. |
| 0:10.97 | A cannonball from Starboard 1 tears the lower purple curtain just left of the skull. This costs 24 sail points, **not** hull: the structure is still at 58. |
| 0:14.81 / 0:18.68 | Two separate cannon hits take the hull to 34 and then 10. The Ghost is disabled, but at about 115 m it is still out of boarding range. |
| 0:20.18 | A rival repeater hits Shearwater. Our crew starts a hull patch. The Ghost's earlier inner seal finishes at 0:20.44, 450 simulation ticks after deployment; its damaged skin still shows. |
| 0:21.84 → 0:22.72 | The last round is a missile. The captain returns to the helm while it is still in flight. Impact, split and salvage all register on tick 746. The magazine went from 70 to 66 over four battery shots. |
| 0:23.65 → end | Our repair tool starts running independently. The enemy rig and three large hull sections drift apart. The puncture is still visible in the detached sail. |

**If you want the ship instead**, do not fire that missile. Stop your crew's volley too. After disabling the rival, close to less than 64 m and use **B**. Fight the captain or settle terms, then appoint a skipper. [Boarding guide](../../Docs/First-voyage.html) · [Older Stage-M boarding film](../Underway/Underway.mp4) (different build and balance).

### How it was checked

- The [recorder](../../Tests/LastSalvo/README.md) checked the archive digest and all 97 payloads, extracted just the executable and 75 site files to a private directory, and verified the index, script and CSS served by that process. No personal saves, microphone, live crew or remote services were used. The isolated local process stopped, released its port and its disposable files were removed. [Launch receipt](take-10-enbi0t0a/receipt.json)
- The [trace](take-10-enbi0t0a/take.json) holds 824 observed world updates, 228 hidden HUD samples, input times, selected event fields and the retained capture timestamps. The two clocks measure arrival, not exact latency. [Verification](take-10-enbi0t0a/verification.json) matches five distinct triggers to launches and hits on #34, the captain's actual stations, target, wounds, charges and disposition.
- 1,632 decoded frames, 1,631 meaningful changes at the declared reduced-size threshold. About 59.56 changes/s, 37.8 ms largest frame gap. Seven intervals exceed 1/30 s. Presentation timestamps matched the recorded timestamps after the 1.124 s pre-input leader trim, at the precision reported by ffprobe. This measures the recording, **not** game FPS. The four [plate](take-10-enbi0t0a/Damage.png) crops match decoded RGB bytes without resizing. Captions and timestamps are in the margins only.
- Only `take-10-enbi0t0a` is the selected take. `practice-*` are short camera and control rehearsals; `take-10-mnmdu8bd` is a rejected first recording whose encoder missed part of the opening. Do not present those as verified footage. [Integrity list](SHA256SUMS.txt)
