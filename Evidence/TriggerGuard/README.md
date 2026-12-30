# The other Silk Knife · Flight 04.3

[Player card](../Release043/Two-Ships.png) · [Release](../Release043/RESULTS.md) · [Test instructions](../../Tests/TriggerGuard/README.md)

**Which ship did you mean?** Two players can fly the same design. In this match Meridian chose Reef’s **#34 Silk Knife** at 76 m. Reef docked while Meridian held the Storm lance button. The next lock was Gale’s **#36 Silk Knife**, on the other side at 52 m. The button still said *Storm lance*.

- **04.2** sent a shot to the new rival on release. Gale lost 42 hull and the captain started an 18-second recharge, without choosing to attack Gale. This happened both with the mouse and with Space on the focused Gunnery row.
- **04.3** sent no command in the same two situations. The lance stayed ready. A new click, or returning focus to the new row and pressing Space, fired once. The matching bolt hit #36 for 42. No ordinary ammunition was spent by the captain’s lance.
- **The raw key is different.** With focus on the flight view, Space still acts on key-down, not key-up. This is not a charge weapon and the change does not undo a shot already launched. Check the number first. A crew signal and a human trigger are separate choices.

## The real match

Three browser clients joined one temporary private match. Each held gesture spanned a real dock and a change of lock. Observations include the original chart order, the intervening lock, outgoing commands, projectile ID and destination, cooldown and wounds. Neither a timeout nor merely hiding a control counts as success. The trace requires at least 18 host simulation ticks between observed lock change and the post-release reading.

| Player under test | Pointer on lower bar | Space on focused K row | Result at release |
|---|---|---|---|
| 04.2 ZIP | [click](click-6yeefdb8/shots/watch.json) | [row](row-hq57clf3/shots/watch.json) | Both fired at #36. Intentional failure controls. |
| 04.3 publish | [click](click-amzu59c8/shots/watch.json) | [row](row-_tw7l7t1/shots/watch.json) | Neither fired. |
| 04.3 ZIP | [click](click-unk_t96l/shots/watch.json) | [row](row-fbvvxxrv/shots/watch.json) | Neither fired. |
| 04.3 rebuilt from kit | [click](../Release043/Source/Build%2004.3/Evidence/TriggerGuard/click-up1e_nbd/shots/watch.json) | [row](../Release043/Source/Build%2004.3/Evidence/TriggerGuard/row-exnpktfa/shots/watch.json) | Neither fired. |

Each corrected run then recorded one deliberate launch and one wound. [Held](click-unk_t96l/shots/01-Locked.png) · [new number](click-unk_t96l/shots/02-Fallback.png) · [release](click-unk_t96l/shots/03-Released.png) · [fresh shot](click-unk_t96l/shots/04-Fresh.png). Compare [04.2 on release](click-6yeefdb8/shots/03-Released.png). The four updated full frames are the game as recorded. The player card cuts five 1:1 rectangles from three of them and places notes outside them.

## What changed in the code

The old generic `primary` label always ran against the current context. The displayed command now carries the ship and hand, station revision, room and slot, target, section, round, foe, pending request and action. The command is checked again against the current C# view before execution. Flight checks the pointer gesture and parks keyboard focus when a row vanishes; the Unity HUD checks the down/up pair. A changing simulation tick or moving ship does not invalidate a shot. This is a user-input guard, not a new wire protocol or a trust boundary. The host still adjudicates normal orders.

- **Real C# orders, different transition.** In the codec fixture, four other hands destroy #1 with missiles. The replacement is another Silk Knife, #38. The same suite also changes a captain’s lock and section, a lookout’s target, gun section, round, mount, station revision after returning, and a pending seat request. It submits the old command before another UI repaint and checks that a stable fresh command survives 12 ticks. Four hulls. [04.2: 4 pass, 36 fail](Before.txt) → [04.3: 40 pass](After.txt). The rebuilt kit produced the same 40 passing lines.
- **Managed Unity HUD.** Replayed down, a change of rival, repaint and release on the lower bar and in Gunnery, four designs at two sizes. [Stale cancellations: 0/16 → 16/16; fresh: 16/16 in both](Canvas.txt). The layout check now verifies the bound primary and the corresponding row rather than expecting the retired literal. The [project](../Release043/NativeLayout/actual.json) and [extracted sources](Native043/actual.json) agree after normalizing input paths. These are managed calls to the real HUD with a test GUI boundary, **not** native Unity screenshots or device input.

From the workspace root, `python -B Tests/Release043/receipts.py` checks the two versions’ served files against their actual ZIPs and re-evaluates all eight traces, including the known-bad baseline. `python -B Tests/TriggerGuard/trace.py --baseline Evidence/TriggerGuard/click-6yeefdb8` explicitly requires a stale shot. Never use that flag as a pass criterion on a new build. The packaged developer kit includes the core and live trigger trials; archive-to-archive comparisons and saved evidence stay in the main workspace.
