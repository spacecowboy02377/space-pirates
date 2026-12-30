# Chain of command · 91

From `D:/space pirates`: `python -B Tests/ChainOfCommand/run.py`. [Two identical offline replays](run-yxi77o1v/audit.log), [inputs](run-yxi77o1v/inputs.sha256), [build](run-yxi77o1v/build.log). Seven passed, one HUD failure (exit 1).

**Reproduce:** append `withdraw held-colours`. Disable the defending ship, start a drive patch, kill its captain with five boarding shots and stay below without settling. At +330 ticks the captain sees “Medbay · 0 s” for 570 ticks (19 s). `Prize.cs:100` blocks recovery during surrender; `Instruments.cs:212–219` returns before showing terms. The robot repairs the drive. Terms expire at +900; the original captain steers at +901. Early withdrawal restores the captain at +330. Show the terms deadline without enabling commands.

Two failed raids preserved rank. Across ten trips from three to twelve players, all 75 payments reconciled. The officers could repair, fight and mine, not steer or bank. In four matched timing pairs a fresh captain defeated one officer but lost to two. The same officer won alone after respawning against the still-wounded captain. No rule changes.
