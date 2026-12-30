# Three Flags | simultaneous boarding

From `D:/space pirates` (offline test project, no packages):

- `dotnet run --project Tests/ThreeFlags -c Release` — 11/13 passed. Exit 1: one defect in both settlements.
- `dotnet run --project Tests/ThreeFlags -c Release -- Allegiance BountyAllegiance` — rechecked separately, both red:

- `Allegiance`: frame 3054: allied #2 pinned flagship #36 after accept; strike and dock denied, B return unblocked dock same frame
- `BountyAllegiance`: frame 3054: allied #2 pinned flagship #36 after execute; strike and dock denied, B return unblocked dock same frame

**Reproduction.** Red and Blue board Grey. Grey repairs, captures Blue and appoints its captain. Blue boards Red and moves below. Red repairs, defeats Grey's captain and takes Grey, inheriting Blue. The live Blue captain is now an ally but still sitting in Red's cabin. After 35 seconds, Red is at Anchorage with zero combat lock. Its armed cabin officer cannot strike the ally and its captain cannot dock. Blue's Stations → B return lets Red dock without advancing the clock. No lost return command here; the wrong ship is dependent on another player's cooperation.

**Recommendation only.** In `Simulation/Prize.cs`, `Capture` recalls people on the prize (line 165), then changes escort leaders (181–186). After the final faction assignments, use the existing `Return` on any remaining away hand whose home and current deck now share `Faction()`, in either direction. Leave hostile third parties aboard and keep the two-sided `Exchange.cs:80` docking guard. Do not simply permit docking with an away team.

**Controls.** 11 passed separately: FullDeck, Succession, OutOfRange, Dense, Crossfire, Withdrawals, Deadline, Mutiny, HomeLoss, Counterboard, Docking. FullDeck uses 32 connected sessions, 24 simultaneous invaders, each withdrawing through B and reboarding before bounty/rescue. Dense covers the refused over-cap merge, rival acceptance and stale claim. `yield` is open, not addressed to a named faction; first eligible settlement wins. Only in-memory `GameSession` joins, orders, ticks, disconnect/resume and `Instruments` controls; normal spawns, no direct world writes or injected damage.
