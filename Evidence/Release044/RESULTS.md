# Flight 04.4 · A match can outlast its first captain

**Play:** double-click `PLAY-04-4.cmd` in the [project root](../../START-HERE.md). To share a clean copy, send `Builds/Milestones/Flight-04-4.zip`, not a folder with someone’s banked progress. Extract first. Its launchers are `PLAY.cmd` and `HOST.cmd`. 04.3 and all prior versions stay separate; no save has been moved.

- **Solo:** pick a hull and try Raid for the boarding drill, Free sail to try mining without AI raiders. Dock to bank progress.
- **Private PvP:** use Host match to play as host, or start `HOST-04-4.cmd` once to run a world without taking a player seat. The standalone console defaults to this PC only. Friends on a trusted LAN or private VPN need the operator’s private address, port and a fresh match code. Traffic is not encrypted. Do not forward the port to the internet. Everyone uses **Join crew**; launch with **Captain a rival ship**, then invite by **HUD #**, not design. Enter in the console ends the match. A completely empty world resets after 90 seconds. [Quick card](Harbour.png) · [Private match guide](../../Docs/Private-match.html).
- **Damage control:** cabin lights mark the side needing attention during the three-second tool placement. Blue marks the autonomous 15-second seal. Air continues escaping until it seals. Amber warns about the remaining air or pressure. A sealed cabin can still have an exterior wound. Check the repair list with **H**. [Three real cabin views](Keelwing.png).
- **Other fixes:** a saturated projectile pool now reports a fire limit instead of sending the gunner to change aim. An inherited helm clears the outdated captain-only warning. The launch count is visible for a new rival ship in both clients, not just for a hosted match.

## What ran

**Crew sizes and handover.** The [launch matrix](Berths/berths.json) uses the shipped join menu, a player and hired hands on each fresh private host. Every design launched at each size 3–12; four is recommended. Each of the 40 crews had one captain (240), two officers (160 each), and deckhands (120 each) for the remaining slots. This is **not** a claim that all seats in these 40 runs were occupied by people. Separately, the [TCP run](Harbour/live.log) filled a standalone match with 32 simultaneous scripted clients (12/12/8). The [three-browser trial](HostUI/party.json) checked officer denial, captain exit, a working successor, a live rival, return as an officer and explicit shutdown. The match operator is independent of the helm. A player-hosted match still ends on host loss. No public matchmaking, permanent online bank or internet latency test.

**Playthroughs.** The [captured routes](Contact.jpg) include the ordinary ZIP’s launch, controls, mining, docking, combat, boarding, surrender and crew play. Each hull captured a rival at 60 m and gave a subordinate command of it, issued an order, then recalled it. Hold figures describe the observed route, not fixed payouts. The last three columns are separate short **two-ship helm** samples in Chrome on this PC, High at 1920 × 1080, RTX 3080 via ANGLE D3D11. These measure browser callbacks, not GPU timings, frame-time guarantees or a Unity benchmark. [Raw samples](../PortProof/voyages-_9ogg3ut/Frames/Flight-High.json).

| Captain’s hull | Captured | Terms · observed cargo | Draws | Triangles | Median / p95 |
|---|---|---|---:|---:|---:|
| 02 Keelwing | #34 Silk Knife | execute · 205 hold | 254 | 857,502 | 8.3 / 8.4 ms |
| 05 Silk Knife | #34 Shearwater | accept · 160 hold | 250 | 880,862 | 8.3 / 8.4 ms |
| 10 Shearwater | #34 Secondhand Ghost | execute · 205 hold | 212 | 780,344 | 8.3 / 8.4 ms |
| 24 Secondhand Ghost | #34 Keelwing | accept · 160 hold | 228 | 908,818 | 8.3 / 8.4 ms |

The first launch, shop purchase, save and real relaunch restored hull 05 with 165 credits. The manual broadside spent one round (70 → 69); releasing a held command during a same-name target change sent no shot to the replacement. Three-browser combat included a curtain tear, combat-locked docking, tool placement, autonomous work and rejoin. From the bow, 70 generated voice frames reached the nearby listener and zero reached the distant one. No personal microphone input. The independently rebuilt player repeated the walkthroughs. Interruption and four deliberate startup failures were checked for the **expected** refusals and cleanup. Seven altered observations were rejected.

**Rules and rendering.** The [deep regression](../Regression/deep-20261230T055235Z-ph3ergnd/summary.json) passed 28 projects including RoutePlan, MarketFix and OpenWorld. [PvP](../Regression/pvp-20261230T055235Z-qc22ydvo/summary.json) passed 7. [Contracts](../Harbour/versionsB/contracts.json) passed 11 including MountLock and RadioWatch on unchanged inputs. Two [32-seat simulation battles](../Armada/HarbourCheckA/index.json) including a player host each reported 29.999 Hz and 8,038 snapshots. No delayed walk input moved the helm on promotion. The cabin test used 13 state samples and 18 matched WebGL renders across three quality settings, with 18 same-input controls. The existing four-light pool was reused. This is a rendering check, not an FPS improvement claim.

**Native limit.** Flight is a Windows x64 .NET host and WebGL 2 renderer, not a Unity player. Both clients use the same C# game rules. The managed API build against Unity 2022.3.57f1 and HDRP 14.0.11, surface checks and ten offline smoke checks passed. The HUD recorders agreed across 3,600 repaints; there were 26 clean managed resource cases and 636 control checks across 45 controls. These tests do not demonstrate native pixels. The previous Unity launch stopped at licensing. An eligible Editor seat must be activated privately in Hub and import completed before [building the native player](../../Tools/UnityReady/README.md) and [measuring it](../../Tools/PlayerSmoke/README.md). Use the workspace or developer kit for these tools. Native GPU quality, devices, transfer across PCs and a human playtest remain unverified.

## Packages and repeatability

All three are in `Builds/Milestones/`. The Unity ZIP is source only. The developer ZIP includes both clients and the editable ship scenes. [Change inventory](Release.json) · [Local launcher and served files](menu.log) · [SHA-256 list](SHA256SUMS.txt).

| File | SHA-256 |
|---|---|
| `Flight-04-4.zip` | `0981dcb1a8c1e584b7d709866793b3fd4e5b5af5399361f621f0d9c1ba1686aa` |
| `Unity-04-4-source.zip` | `000ec6c55bc8c52f47e31be61af462ceaae4467d24790bd181f66eae859543a6` |
| `Solar-Cutthroats-04-4-developer.zip` | `dc4db93861d2f0dbe471c26e7f1365ce413aa8e03307bd8af08d624277265e10` |

Two clean same-machine builds produced byte-identical sets of three archives. 98 player payloads, 75 site files, 177 Unity payloads, 431 developer inputs. The comparison checked every import edge of the 44 JS inputs and rebuilt the prior JS and Windows host by rolling back the reviewed changes. Strict third-party notices passed. Both [source bakes](../FleetProof/source-j113qccm/result.json) agreed across 68 outputs. Blender 5.2.2 opened all four packed `.blend` files in the extracted developer kit offline: 46/43/41/45 renderers respectively, five cameras each. This checks reproducibility, not the final art standard. Four concept designs and their individual source approvals remain locked in [approved.json](../../Art/Locked/approved.json).

### Repeat from the project root

```text
python -B Tests/Release044/verify.py --host
python -B Tests/Release044/receipts.py
python -B Tests/Release044/card.py --check
python -B Tests/Notices/check.py --flight Builds/Milestones/Flight-04-4.zip --unity Builds/Milestones/Unity-04-4-source.zip --strict
python -B Tests/Armada/verify.py HarbourCheckA
sha256sum --check --quiet Evidence/Release044/SHA256SUMS.txt
```

These check retained observations and rebuild or compare artifacts, not new live battles. For a fresh crew trial, extract the clean player ZIP in an empty folder. Use `python -B Tests/Release044/berths.py PATH_TO_EXTRACTED/Builds/Playtest NEW_OUTPUT_DIR` (Chrome, loopback and synthetic participants). Add `--short` for 02 at both extremes. To check a running versioned launcher without taking a voyage, use `python -B Tests/Release044/menu.py PORT` with its displayed loopback **web** port. `--operator` separately starts and stops an empty loopback match on an ephemeral port. Keep all QA saves out of the player’s folder.
