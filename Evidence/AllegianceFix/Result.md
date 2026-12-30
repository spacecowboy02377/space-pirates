# Simultaneous boarding — allegiance fix

`Prize.cs` now recalls away hands in either direction once both ships belong to the winning fleet. Existing prize evacuation, hostile assaults, authority, rescue and the two-sided docking guard are unchanged.

**Red → green:** both ThreeFlags allegiance cases reproduced at frame 3054 and now pass. `Tests/AllegianceFix` went 0/3 → 3/3: an escort captures a flagship, both newly allied parties return to their proper stations with movement cleared, a rival can still fight and block docking, and bounty rescue works with and without a spare hull. PrizeAudit 43/43, TradeAudit 34/34, Succession 35/35. Controls: PrizeFix 5/5 and BridgeDeck 51/51.

**ThreeFlags 10/13 → 12/13, not 13/13.** `Docking` fails before and after, with no capture. At frame 1035 the expected ships are actually docked (Grey and Blue true, Red false). On successful host retry, `Session/GameSession.cs:67` calls `Warn("")` to clear a denial and increments `NoticeId`. `Tests/ThreeFlags/Battle.cs:51` interprets this as a rejection. The host's `Input` result is authoritative; only peer sends need the notice check. Neither file was changed.

See `Red.log` (including a read-only diagnostic of the original Docking case), `Trial.log` and `Controls.log` for commands and output. Run from `D:/space pirates` with a fresh `--artifacts-path` per invocation and `--disable-build-servers`.
