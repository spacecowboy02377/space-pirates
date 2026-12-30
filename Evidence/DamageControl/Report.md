# Check-D · private damage-control playtest

**Two gameplay cases passed. One HUD regression failed.** No blocked movement, deployment, autonomous repair, refill or recovery path was observed. The combined command exits **1** because of the reproducible misleading repair prompt; no game files were changed.

Tested 2026-12-29 against the unchanged `Evidence/Builds/Check-D/Builds/Playtest/SolarCutthroats.exe` on `http://127.0.0.1:39186`. Chrome 159.0.8154.113, Playwright 1.55.0, two isolated muted headless 960×600 Lean clients per match. Each test opens a new private Free sail match: Keelwing host and Secondhand Ghost rival, three hands per ship. Test inputs were normal keys and UI controls. The Check-D child exited and its port was released.

## Results

| Case | Player-visible outcome | Timing from HUD transitions |
|---|---|---|
| [Cabin seal](damage.json) · PASS | A single Port 1 cannon shot consumed one round (70 → 69). The shooter saw “Hull hit”; the rival saw “Hull breached • losing air”, the R alert and Hull −24. At the helm while the robot worked, pressure fell from 91 through 80 to 68 kPa. | 3.022 s placement, 14.958 s hands free |
| [Exterior plating](damage.json) · PASS | The sealed hole remained **Outer skin**, 76% structure. Pressure returned to 100 kPa in 5.648 s; reserve stayed at 83%. On the top deck the captain deployed a second robot on that same wound and returned below. Both ships then showed the rival at 100% hull; Repairs said no damage and reserve was still 83%. | 3.026 s placement, 14.966 s hands free |
| [Oxygen](oxygen.json) · PASS | In a fresh match, `2` → `6` exposed the captain under the keel. Health stayed 240 until depletion, then fell. Returning with `2` stopped the loss at 213 HP; the tank rose from 0.3 to 30.0 s without further damage. Ship air, pressure and hull remained full. | 29.968 s to empty alert, 29.969 s to first observed HP loss, 2.967 s to refill |
| [Assigned-leak prompt](prompt.json) · **FAIL** | The only hole was already being patched; the HUD still advertised a command that the game rejected. | Repeatable while the hands-free meter is active |

The one-decimal tank first showed **0.0 s** at 29.891 s, while the whole-second alarm still showed **1 s** for another 0.077 s. An initial probe assumed those display edges were identical. The regression records both, requires both to reach zero on time, and checks that neither display is positive when HP starts falling. Timings measure observation, not simulation frame precision. Screenshots are taken after their triggering samples, so moving values can differ slightly.

## DC-01 · Repair command advertised when no action is available

**Severity:** Low, misleading combat instruction. **Reproduction:** `node Playtest/qa/damage.mjs prompt` from the project root. Reproduced independently and in the full run.

1. In the rival’s **H** panel set **Repair watch → Standby**, close it, and press **2**. On the host use **T**, **4**, default Hull aim; wait past the six-second join protection and press **Space** once. Do not order a volley.
2. Confirm there is exactly one Hull −24 air leak. On the rival press **R** and stay still until “Robot working • hands free”. Press **1** to leave the cabin.
3. At the helm, follow “1 AIR LEAK • R TO REPAIR” by pressing **R** again while the meter advances.

**Expected:** Keep the live-leak warning and show that the robot is working, but advertise R only when another unattended wound exists. **Actual:** “No unattended damage” appears directly under the persistent “R TO REPAIR” instruction. The robot continues, so this is not a stalled repair. The player-side workaround is to wait for the seal, then repair the remaining plating outside. No browser exception accompanied the mismatch.

[Simultaneous prompt, denial and meter](prompt-01-advertised-action.png) · [JSON failure and both clients’ HUDs](prompt.json)

## Captures and reruns

[Leak](damage-01-breach.png) → [At helm, robot working](damage-02-hands-free.png) → [Residual skin](damage-03-outer-skin.png) → [Exterior deployment](damage-03b-exterior-placement.png) → [Restored hull](damage-04-restored.png) · [Empty suit](oxygen-01-exhausted.png) → [Refilled below](oxygen-02-refilled.png)

[Run instructions](../../Tests/DamageControl/README.md) · [Executable scenarios](../../Playtest/qa/damage.mjs). `node Playtest/qa/damage.mjs damage` and `node Playtest/qa/damage.mjs oxygen` isolate the gameplay paths. The unqualified command runs both plus the failing prompt regression. This report covers the Check-D playtest executable only, not Unity or other builds.
