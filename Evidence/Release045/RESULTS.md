# Flight 04.5 · Boarding in Earth’s shadow

**Play:** `D:\space pirates\PLAY-04-5.cmd` · [Controls and older saves](../../START-HERE.md) · [40 player captures](Contact.jpg) · [Join a crew](Harbour.png)

The Earth now blocks direct sunlight. Rail lanterns illuminate the occupied deck. A stern cutaway and cyan marker keep your pirate in view during a boarding fight. The cutaway is local to the occupied deck: the other ship and the underlying damage model are intact. The four approved designs, shared rules, network protocol and Windows host are unchanged from 04.4. Do not mix versions in one match. The new launcher has its own bank; old saves were not moved.

## What ran

**Flight** is the standalone Windows x64 host with a WebGL 2 client. [Menu check](menu.log) compared the served page, JS, CSS, radio worklet and four hulls to the ZIP, then started and stopped an empty operator match on loopback. To play together use a trusted LAN or private VPN. Raw private transport is not encrypted. No public matchmaking, public server, persistent online accounts or tested internet play is implied.

**Crew.** All [40 launch combinations](Berths/berths.json) passed in the shipped UI: 02, 05, 10 and 24 at every starting size from 3 to 12 including the captain. One test player plus hired hands, not 40 simultaneous crews. Each had a 240 HP captain, two 160 HP officers and 120 HP deckhands for the remaining seats. [Operator tests](Harbour/live.log) separately ran 32 simultaneous scripted TCP clients in three crews (12/12/8), advancing 90 ticks in 2.99 seconds. The [three-client test](HostUI/party.json) covered joining by ship number, steering permissions, succession, rejoin and the operator’s shutdown. [Armada](../Armada/HarbourCheckA/index.json) repeated the player-host battles against the same C# rules: 8,038 snapshots at 29.999 Hz in each run, no stale walking acceleration on promotion.

**Flight routes.** [Extracted player](../PortProof/voyages-swlzs17z/summary.json) and [first clean rebuild](Source/Build%2004.5/Evidence/PortProof/voyages-v4sbz0gi/summary.json) both launched all ships, restored a purchase after restart (05, 165 cr), mined, docked, disabled and captured a rival at 60 m, promoted a prize captain, issued an order and recalled the ship. The cargo below is an observation, not a fixed reward. The performance samples are short **two-ship helm** runs at High, 1920 × 1080 on this PC, RTX 3080 through ANGLE D3D11. [Browser frame intervals](../PortProof/voyages-swlzs17z/Frames/Flight-High.json) are not GPU timings, a 32-player benchmark or a Unity frame-rate guarantee.

| Hull | Rival #34 | Terms · cargo | Draws | Triangles | Median / p95 |
|---|---|---|---:|---:|---:|
| 02 Keelwing | Silk Knife | execute · 205 | 254 | 857,502 | 8.3 / 8.4 ms |
| 05 Silk Knife | Shearwater | accept · 160 | 250 | 880,862 | 8.3 / 8.4 ms |
| 10 Shearwater | Secondhand Ghost | execute · 205 | 212 | 780,344 | 8.3 / 8.4 ms |
| 24 Secondhand Ghost | Keelwing | accept · 160 | 211 | 777,686 | 8.3 / 8.4 ms |

Three clients saw a curtain torn, combat docking denied, a 3-second placement followed by autonomous 15-second repair, then rejoin. The bow voice test delivered all 70 generated frames nearby, none beyond range; the rebuild delivered 71 and zero respectively. No person’s microphone was used. In separate tests a volley signal spent no ammunition until the gunner fired (70 → 69). With two same-design rivals, switching the target under a held click or keyboard row sent no command on release. A fresh trigger then landed a wound. Interruption and four deliberate failure cases all produced the expected refusals and cleanup.

**Graphics.** [Solar transit](../Umbra/RESULTS.md): four circuits of 148.60–185.33 seconds under continuous forward input. The clean rebuild passed 84 matched daylight, limb and night pairs. [Deck lanterns](../Binnacle/RESULTS.md): 12 night comparisons, 144 views including 12-v-12 in-memory boarding. Cabin alarms: 18 comparisons and 18 identical-input controls. [Stern watch](../Gallery/RESULTS.md): 192 paired layouts, 112 personal markers per client, 28 two-person coverage tests. [Sail glow](../Suncloth/RESULTS.md): painted fabric emissive expression checked against the installed HDRP shader, not a native framebuffer.

**Rules and native scope.** All [28 world projects](../Regression/deep-20261230T080255Z-xm2qrj0f/summary.json), [seven PvP projects](../Regression/pvp-20261230T080255Z-_0dc9m61/summary.json) and [11 compatibility suites](Contracts.json) passed, including the earlier RoutePlan, MarketFix, OpenWorld, MountLock and RadioWatch failures. The managed build, surface checks and ten offline smoke checks passed; 3,600 HUD repaints matched the extracted Unity source, 27 resource cases passed, and 636 checks covered 45 controls. The last native build stopped at licensing. No native Unity player, HDRP frame timing, real microphone or remote human playtest is claimed. After private activation and import, use the workspace or developer kit for [building](../../Tools/UnityReady/README.md) and [smoke testing](../../Tools/PlayerSmoke/README.md).

## Reproducibility

Two fresh extractions on this machine reproduced every byte of all three archives, using the local SDK and dependencies. The developer kit has 459 portable inputs; the Unity project has 178 payloads. Both the original and clean kit rebuilt 68 assets. [Release comparison](Release.json) checked the 04.4 → 04.5 delta, restored the prior JS graph, reproduced both bundles and matched the compiled Windows EXE. The offline check covered 98 player payloads including 75 site files. [Recorded checks](replay.log) reject seven gameplay and six rendering observation faults.

| `Builds/Milestones/` | SHA-256 |
|---|---|
| `Flight-04-5.zip` | `e80407e85d29fce78ffdf8aba2f4bcb0a4962dcc70e0db67e83d84660015bad7` |
| `Unity-04-5-source.zip` | `0d7241ffa39f0aa85888f35c3c133e59b96029021f9cde3fffaeffb08de67d28` |
| `Solar-Cutthroats-04-5-developer.zip` | `edf6265d7eda7f2d94b48ecf9efb8744c81e337059b1ee00665effc25ad2b400` |

Run from the full project root, with new work kept out of frozen evidence folders:

```text
python -B Tests/Release045/verify.py --host
python -B Tests/Release045/receipts.py
python -B Tests/Release045/card.py --check
python -B Tests/Notices/check.py --flight Builds/Milestones/Flight-04-5.zip --unity Builds/Milestones/Unity-04-5-source.zip --strict
sha256sum --check --quiet Evidence/Release045/SHA256SUMS.txt
```

The [file list](SHA256SUMS.txt) covers the immutable packages, launchers, release checks and selected evidence, not a writable installation, saves or rolling development sources.
