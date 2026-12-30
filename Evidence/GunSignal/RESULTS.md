# Passing the target · Flight 04.2

[Three-step gunner card](../Release042/Broadside.jpg) · [How to repeat](../../Tests/GunSignal/README.md) · [Windows run](../Release042/Signal/report.json) · [Player commands and observed snapshots](../Release042/Signal/watch.json)

**F at the helm is an order, not a trigger for other players.** A captain can call a ship and section to the battery and lookout crews. Hired guns obey when able. A player can ignore the signal, match it or keep an independent target. Read the station labels: F at a battery switches rounds, not orders. At a lookout L screens incoming shots, Space shoots.

## An actual four-seat match

The unmodified Windows player ran on this machine. Four isolated Chrome sessions used normal inputs over a private connection. The match had one captain, one officer on Port 1, one officer at bow watch and a rival captain with hired hands. These are scripted player seats, not four testers on different machines. No real microphone was used.

1. Cirrus aboard **#1 Keelwing** called the fore curtain on **#36 Secondhand Ghost** with F. Both the [helm](../Release042/Signal/01-Helm.png) and [bow watch](../Release042/Signal/02-Lookout.png) showed the order. Bishop still had **Iron 2**, not the rival, selected at the gun. The [K panel](../Release042/Signal/03-Match.png) offered **Match #36** at five sizes from 800 × 520 to 1920 × 1080.
2. With that row focused and Space held, the captain [withdrew the order](../Release042/Signal/04-Withdrawn.png). Releasing Space did not select a different action, fire a shot or spend a round. On a fresh signal the officer and lookout matched by keyboard and pointer. The [new lock](../Release042/Signal/05-Aligned.png) cost no ammunition: still 70.
3. A single [manual cannon shot](../Release042/Signal/06-Fired.png) cost **one** round and dealt **24** to the fore curtain. The [other captain](../Release042/Signal/07-Torn.png) could see the hole. A second Hold cleared the order, not the gunner’s personal lock. The host left; all four returned to the menu.

## Guardrails

- The previous build had no live gunner prompt or Match command. Under the same held-helm test, F alone over three seconds accounted for 55 damage with two hired hands and zero with all player seats. This remains intentional. The strict crew check failed on the earlier UI and passed on the new one without changing the damage table. [Both verdicts and measurements](Crew.txt).
- Only the shared instruments and panel interpret the signal. Match binds the ship, hand, station revision, exact target and section shown. It never copies the weapon or trim. A changed order or station invalidates the old button. Matching does not fire the gun or bypass a blocked arc. Higher-priority survival warnings still take precedence. The host still judges the actual shot.
- [Shared session test](Sessions.txt): 02, 05, 10 and 24; crews of 3, 4, 6 and 12; identical rival designs, all seven sections, captain on host or guest. **41** matches of a signal, **17** manual shots, **19** refusals, **16,607** checks including packet observations. Real codec, in-memory transport. [Volley cases and input guards](Intent.txt): 84/84 and 48/48. Repeated in an isolated test tree; the fixture reads the current bound K actions, not retired shortcut strings.
- A [clean rebuild](../Release042/Source/Build%2004.2/Evidence/GunSignal/run-rdmc0rav/report.json) also passed the four-context trial. The JS player and Unity C# client share the session code. Only the Windows Flight renderer was observed in a live game.
