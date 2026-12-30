# Boarding balance — two ships

`python -B Tests/BoardBalance/run.py` from the project root: 31/31 current-behaviour trials, identical twice ([results](results.txt)). `--strict terms` separately reproduces the [UI failure](strict.txt). Offline .NET 8; no player data. Normal launch slots 52.50 m apart, live lance or missiles, `World.Act` and `GameSession.Tick`, 3D hit checks. Scripted inputs, not win rates. At 30 ticks/s, combatants check every 3 ticks; defenders open 3 ticks earlier unless noted. Timings start after a 6-tick landing spread. “Equipped” officers each bought one blade and pistol upgrade with starting pay; no XP modifier.

- **Cutlasses:** Equal captains trade four blows to win; first strike leaves the winner at 40.05 HP. Two equipped officers beat a lone captain in 1.90 s together but lose separately (43.92 HP left). Against captain + officer, solo and pair lose. Adding a stock deckhand wins in 1.90 s by focusing the captain; splitting attacks loses with the defender at 25 HP.
- **Guarded helm:** Starting 14 m from the helm, officers shoot while closing. With two equipped officers down, the deckhand finishes at 21.35 HP; the home captain settles. Three leaks (7 hull, 0 kPa) change settlement, not the five matched fights. A boarding captain + two stock officers force terms but lose the captain: 10.90 s to recover, only 7.17 s of air left (26 salvage). Equipped officers let that party win in two volleys, captain alive, 105 cargo.

**Rules worth reviewing** (under `Unity/Assets/Scripts`):

- `Session/Panels.cs:99` offers a boarding officer both attacks after surrender. `Simulation/Prize.cs:76` rejects both at 4 m, fully recovered.
- `Guns.cs:90` shares personal recovery with battery reload. One officer lands ready; the missile gunner cannot even cut for 6.17 s after landing.
- `Watch.cs:144–154`: neither tested bot captain struck at 3.07 m. Silk Knife yielded to one passive deckhand in 2.90 s at full captain HP, hull and air; Shearwater held.
- `Damage.cs:98–101`, `Prize.cs:85–94`: at 0 kPa, reserve alone permits a full suit refill below. If vacuum takes the captain’s last HP after three cuts, no terms; a blade finish grants them.
