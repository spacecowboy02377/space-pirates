# Solar Cutthroats — private fleet QA

**PASS · 29 December 2026 · Check-D Windows Flight Test (.NET 8 / WebGL)**

Two independent voyages each passed all seven tests. No reproducible gameplay blockers, browser errors or HTTP errors occurred in either full run. This is a real three-client browser test, not a Unity Player run. Atlas, Piper and Sable were live player berths controlled by Playwright; hired crew were not substituted for any of them.

[Ten-frame contact sheet](Fleet-proof.jpg) · [Run A: complete HUD record](run-2026-12-29T07-57-06-154Z/fleet.json) · [Run B: complete HUD record](run-2026-12-29T07-59-11-903Z/fleet.json)

Each run contains 22 original 1440 × 900 PNGs and 39 HUD readings across 13 checkpoints. The host showed `2 LINK` at every checkpoint. All pictures were checked for PNG integrity and dimensions. HUD readings are from the displayed interface, sampled just before the corresponding screenshots; moving readings can change slightly between samples.

## What the players saw

| Action | Observed in both runs | Frames from run A |
|---|---|---|
| Private Free sail | Atlas captained Keelwing #1; Piper was its 160 HP officer. Sable captained Secondhand Ghost #35, 52 m away. | [Target](run-2026-12-29T07-57-06-154Z/01-crews-Atlas.png) · [Officer](run-2026-12-29T07-57-06-154Z/01-crews-Piper.png) |
| Disable, board, surrender | Atlas fired one storm lance at the ion drive and boarded. Sable used **Surrender** at 240 HP, not after a kill. Atlas saw the offer, **Accept their crew** and **Claim bounty**. | [Surrender control](run-2026-12-29T07-57-06-154Z/02-boarded-Sable.png) · [Terms](run-2026-12-29T07-57-06-154Z/03-terms-Atlas.png) · [Colours struck](run-2026-12-29T07-57-06-154Z/03-terms-Sable.png) |
| Recruitment | Accepting moved Sable to Keelwing's lower deck at 120 HP as a deckhand. Pressing `1` produced **Only the captain steers**. | [Recruited and denied](run-2026-12-29T07-57-06-154Z/04-recruited-Sable.png) |
| Human appointment | The initial nominee was **Latch • AI**. Atlas explicitly picked **Piper** by name. Piper went from a rejected helm attempt to **Captain / Helm**, 240 HP, aboard the same #35. The log confirmed “Piper takes command under Atlas.” | [Named selection](run-2026-12-29T07-57-06-154Z/05-nominee-Atlas.png) · [Before](run-2026-12-29T07-57-06-154Z/05-nominee-Piper.png) · [After](run-2026-12-29T07-57-06-154Z/06-appointed-Piper.png) |
| Flagship control | Both charts marked **Gold · 33**. Only Atlas ordered the course. Piper received the order, closed range and could not cancel with `Enter`: **Flagship course • desert in Crew to break away**. | [Order](run-2026-12-29T07-57-06-154Z/07-destination-Atlas.png) · [Rejected override](run-2026-12-29T07-57-06-154Z/08-under-orders-Piper.png) |
| Release and arrival | Atlas clicked **Release helm** before arrival. Piper saw **Helm released • still in fleet**. `Enter` now engaged Piper's own pilot for the same deposit. The ship stopped 22 m away at 0.0 m/s. | [Receipt](run-2026-12-29T07-57-06-154Z/09-released-Piper.png) · [Independent pilot](run-2026-12-29T07-57-06-154Z/10-free-helm-Piper.png) · [Arrival and warning](run-2026-12-29T07-57-06-154Z/11-deposit-Piper.png) |
| Desertion | Piper chose **Desert fleet · −20% power**. Atlas lost recall/order controls and the same target switched from **Fleet orders** to **Storm lance**. Sable stayed a deckhand. Piper could target Keelwing and still saw **Deserter • −20% until victory** after the event log emptied. Neither flagship player received the penalty. | [Before](run-2026-12-29T07-57-06-154Z/11-deposit-Atlas.png) · [Atlas](run-2026-12-29T07-57-06-154Z/12-deserted-Atlas.png) · [Piper](run-2026-12-29T07-57-06-154Z/12-deserted-Piper.png) · [Sable](run-2026-12-29T07-57-06-154Z/12-deserted-Sable.png) · [Persistent warning](run-2026-12-29T07-57-06-154Z/13-rivals-Piper.png) |

Piper's displayed distance to Gold · 33, in metres:

| Run | Before order | Under orders, cancellation denied | Released, still allied | Arrived under own authority |
|---|---:|---:|---:|---:|
| A | 252 | 226 | 196 | 22 |
| B | 252 | 222 | 193 | 22 |

The distance at release is the HUD sample after the rejection toast cleared, not the instant of the click. This test verified the **displayed penalty** and the change in control/hostility. It did not benchmark damage, propulsion, or a subsequent victory clearing the penalty.

## Reproduction and actual commands

Working directory: `D:/space pirates`. Node v20.11.0, installed Chrome 159.0.8154.113, existing `Playtest` dependency `playwright-core`. No installations, build, account, microphone permission, voice actions, debug commands, save purchases or source/runtime edits. Headless Chrome used three isolated contexts with browser mute and the in-game sound toggle off; graphics were Lean. A fresh match code and ephemeral multiplayer port were generated per voyage and never entered in the report. All joins and browser requests targeted loopback. The packaged game's private-match listener uses the existing wildcard bind (`Network/Wire.cs`); this is not a claim of a loopback-only multiplayer listener. No firewall settings were changed.

In one Git Bash terminal, launch the dedicated local QA instance:

```bash
'D:/space pirates/Evidence/Builds/Check-D/Builds/Playtest/SolarCutthroats.exe' --no-browser --port 39185 --saves 'D:/space pirates/Evidence/FleetQA/Saves'
```

In another, run the browser test. It automatically verifies its own exact capture with the Node test runner. This command was used twice with the final harness, returning `7 pass / 0 fail` each time. Both voyages ended from Atlas's Options menu; the other clients returned to their menus.

```bash
node Playtest/qa/fleet.mjs http://127.0.0.1:39185/
```

Commands also run for syntax and offline evidence verification (no server needed):

```bash
node --check Playtest/qa/fleet.mjs && node --check Tests/FleetQA/fleet.test.mjs
node --test Tests/FleetQA/fleet.test.mjs
FLEET_RUN=run-2026-12-29T07-57-06-154Z node --test Tests/FleetQA/fleet.test.mjs
FLEET_RUN=run-2026-12-29T07-59-11-903Z node --test Tests/FleetQA/fleet.test.mjs
```

Syntax checks passed; each pinned audit passed all seven tests. Without `FLEET_RUN`, the audit reads the newest capture. The dedicated server was stopped after testing; its port refused connections, while the pre-existing QA server still returned HTTP 200.

### Test-first history and issues

The evidence assertions were run before each new browser step. Initial RED: missing live crew HUD. Subsequent RED stages were missing boarding/recruitment, named nomination, deposit dispatch, helm release, then desertion. The live runs advanced from 1 to 3, 4, 5, 6 and finally 7 passing groups. [Intermediate HUD records](TDD/) are kept separately; duplicate interim PNGs were discarded. One harness timeout during arrival was a whitespace-sensitive speed selector: [the actual frame](TDD/run-2026-12-29T07-53-51-327Z/fault-Piper.png) already showed 0.0 m/s at 22 m. The driver now waits for the raw HUD's spaced separators and a full stop. The independent speed and distance requirements were not relaxed. No gameplay defect was reproduced.
