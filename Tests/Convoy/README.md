# Convoy — two human crews in Raid

From the project root, with the installed .NET 8 SDK and Git Bash:

```sh
bash Tests/Convoy/run.sh            # four fresh matches + matched outcome comparison
bash Tests/Convoy/run.sh rotate     # full role exchange, settlement, refit and next departure
bash Tests/Convoy/run.sh guard      # dedicated escort, then clear its pending job
bash Tests/Convoy/run.sh --strict   # rotate, then fail on misleading Trade/Enter advice
```

Default success means the behavior and accounting checks passed. `PROMPT` lines are findings, not waived by the strict variant. The current strict run exits 1 **after** both hulls set out again. Re-run against changed rules rather than assuming the pinned ledger is still valid. The runner only prints; it does not write over archived evidence. To check the latest verified inputs, run `sha256sum -c Evidence/Convoy/verified.sha256` at project root. `shared-and-tests.sha256` records the first pass, before a concurrent Instruments update.

## Scope

Four scripted non-bot player seats, not volunteer testing or a rendered-client test. One ordinary `GameSession.Begin` with Raid enabled; three `Request` joins. In-memory `Send/Receive` carries real command packets, denials and compressed 10 Hz snapshots. Only the host ticks at 30 Hz. Player controls go through `Instruments.Press` (row keys checked in the visible panel, F via `secondaryKey`) and `GameSession.Input` for walking. No world edits, repositioning, injected NPCs, preloaded wallets, file saves, game launch, sockets, external packages or code changes to the game. Ordered keys can occur in the same tick. This proves reachable outcomes under deterministic timing, not player reaction times or LAN latency.

`Match.cs` builds on the in-memory peer pattern in ClaimRace/TradeAudit and the human appointment sequence in FleetQA. Unlike TradeAudit's positioned escort fixtures, both crews here use real navigation against the stock Raid watch. Unlike Plunder, neither player crew is a victim. The only boarding is to commission an NPC hull before starting the mining voyage.

## Follow the route

1. Ash hosts with Keelwing, six berths. Birch and Cedar join that crew. At spawn O, G, walk forward/right to the factor, all sign **Take a prize**. O. Lock the nearest raider on Tab. Birch uses lookout 5 and F to mark; Ash selects Ion drive in K, Enter, Space near 110 m, B within boarding range when disabled. Wait for surrender, J → Accept, select Birch by player ID, give the Silk Knife prize to Birch. Dune joins by the prize's ship ID. Ash uses J → Release helm, not desertion. Both P and O once combat ends.
2. All four sign **Gold run**. Cast off. Select Gold #6 on Chart. Ash uses J → Order the Silk Knife there and Enter to go there too. Cedar locks the seam and uses Trade → Mine (M) inside 54 m below 5 m/s. Birch locks Shearwater, selects Hull, fires Space inside 300 m and F for the hired gunners; Dune marks inside 390 m and uses L on incoming shots when ready. The mining ship does not fire. During extraction, probe the ally lock and occupied seam; reselect the hostile.
3. Go together to Gold #3. Swap all duties: Dune below decks on the cutter, Ash at weapons and Cedar on lookout against Secondhand Ghost. For `guard` only, keep the first pairing for both cuts. For the matched controls, swap but hold all escort fire on #3. The only change between these two controls is Cedar's single L at 55% cutter progress. Stop these controls at extraction, before docking.
4. Both P. Check each hull's combat timer and O separately, verify all wallets against Voyage log, cast off and re-dock empty. In `rotate`, buy plating and coils for the respective hulls and suits for both officers. Walk to the factor, sign Iron run on all four seats, cast off and dispatch both hulls to fresh iron. In `guard`, inspect the pending Gold run, escort the former guards to Gold #30, bank, then sign Iron run. No reset between turns.

See `Evidence/Convoy/Findings.md`, `all.log` and `strict.log` for the per-person ledger and prompt reproducer.
