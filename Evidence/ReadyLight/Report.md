# 67 · ReadyLight — when can the next hand fire?

**A new hand got a green light and a real second shot.** In 38 of 60 deliberate early attempts, Flight showed `Ready`, Unity showed `RELOAD 0.0`, and the host launched the selected round and debited one. These are separate trials, not a 38-round volley. All 36 expected launches and six expected strikes worked. [Operator timeline](baseline.tsv) · [Recorded frames](baseline.json) · [Two-run proof](baseline.proof.json)

**Oracle:** with a valid target in arc, wait for both the operator and this physical post. Use the *previous* launch, not the newly selected round. The first accepted repeat by an unchanged operator at 30 Hz was +33 ticks for repeater/point defence, +205 missile, +109 cannon, +94 laser, +540 lance and +21 sidearm. These are measured gates, not rounded display seconds. A guest should wait for a confirming frame; a request is not acceptance.

- `twin/1`: fire a missile from Port 1 (hot) or Port 2 (cold), then give Port 1 to an officer with Repeater selected. At +3 both show 69 rounds, but only cold should fire. **The entire shared Readout was identical** in all four hot/cold pairs, including reverse ammunition, a deckhand and a late join. After the extra shot the guest still saw Ready/69 at +0 and +1, then 1.0 s/68 at +3 and 0.9 s/68 at +6. A +1 *fresh* snapshot also failed (`guest/1-2/1`).
- `watch`, `cut`, `both`, `switch`: replacing a firing bot or disconnected gunner bypassed reload. The returning shooter was correctly refused and saw 6.7 s. A fresh hand on a different gun fired; switching guns did not clear personal recovery. When the hand had fired a repeater and the new post a missile, both showed 1.0 s instead of about 6.7 s at +3. The lance was independent. Lookout K marked Missile ARMED while point defence fired a repeater and logged Battery.
- `quick`, `notice`, `edge`: same-frame retry showed Ready **and** Reloading before confirmation. Both HUDs showed 0.0 on the repeater’s refused +32 tick; +33 fired while the refusal remained visible. A newer steering refusal survived. `duel`: at 4 m the missile officer saw 6.2 s and was told to close range even for a sidearm. The fresh relief officer could immediately deal 43 blade or 32 sidearm damage. Both weapons worked for the shooter after recovery.
- `port`, `harbour`, `hold`: actual mid-cycle docking was refused by combat lock, not silently serviced. Docking succeeded at +961 after the missile. Holding 320 real frames let service reach a guest still seeing 6.7 s/69: the strip switched to Market and 70 rounds, but Flight said Ready and Unity showed zero. Space went ashore, not to the trigger. Remounting after departure fired normally.

**Patch advice:** expose one contextual state and remaining ticks from `Instruments.View` to K and both HUDs. Use the longer hand/post gate for batteries and watch, personal recovery in duels, ship charge for lance. Docked supersedes Ready. Show Pending for unconfirmed station/shot requests; never predict ammo. Round a positive wait upward. Explain recovery before range, and invalidate only the matching stale refusal on confirmed readiness or context change, preserving newer notices.

```text
python -B Tests/ReadyLight/run.py           # frozen baseline, strict exit 1
python -B Tests/ReadyLight/run.py --verify  # hashes, coverage and re-score; exit 0
python -B Tests/ReadyLight/run.py --current # parent integration; separate current.*
```

Two isolated .NET 8/Node runs matched: 189 samples, 104 scored actions, 266 unmet checks across 111 samples (not distinct bugs). Real Direct/GameSession over memory-only Wire, Flight.Press/Update, CanvasHud Sail/Tray text, Bridge.Frame and JS Readout.paint with recording surfaces. No state injection, editor/player, sockets, saves, downloads, UI pixel or network-latency claims. `baseline.zip` freezes the inputs; no production changes.
