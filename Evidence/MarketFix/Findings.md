# Shipwright funding and mining deadlines

- [Before](audit-red.txt): eight successive fresh admissions spent 1,385 credits, maxing the docked hull. All five 60-second cuts took 1,801 ticks.
- [After](audit-all.txt): the same baskets spent 155 credits on the first fitting only. Host balance: 250. All 32 deposits paid on their posted tick, including 60 seconds at 1,800 ticks. TradeAudit: 34/34 passed.
- [New C# 9 checks](checks.txt): three active crew, same-name buyers, gear and exact earned balance, an outbound and return iron voyage, peer reuse, ticket resumption, captain handovers, remote funding consistency, the display on every tick of a minute, cancellation and seeded/restored progress. [Wallet red](wallet-red.txt) and [display red](display-red.txt) show the failing controls before implementation.
- [Trials](trials.txt): all four hull laps, four battle drills and 108,000 soak ticks. Also passed: [Simulation](simulation.txt), [Session](session.txt), [Succession](succession.txt) and [ShipLog](shiplog.txt).

## Panel contract

`public static bool World.CanFundRefit(World w, Hand h, Ship s, int item)` checks shipwright funding for items 0–3, not location or tier. For an available fitting with `h.credits >= World.Prices[item]`, a false result means **“Sign-on pay reserved for gear. Earn credits at sea.”** Check fitted level and insufficient total cash separately first. The host enforces the same rule.

A crew member buying the very first fitting on a bare hull can use their own starting wallet. One buying captain can also use theirs. A later arrival or replacement captain cannot create another allowance. Personal gear uses sign-on money first; other hands can spend their earnings without needing to replenish the money already spent on gear. No extra funds are issued. The optional snapshot list `World.refitBackers` uses hull and hand IDs, not names, connection numbers or tickets. There are no changes to order formats, protocol number or solo ledgers.

Extraction recovers the nearest whole tick from `Deposit.progress`, advances once per active step and derives public seconds by division. This avoids both accumulated float drift and a second clock that could disagree with a fixture or snapshot.

## Reproduce locally

From `Tests/MarketFix` in Git Bash, with the installed .NET 8 SDK and the existing source-free NuGet config:

```bash
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1 DOTNET_NOLOGO=1
for p in MarketFix TradeAudit Trials; do
  out="D:/space pirates/Evidence/MarketFix/recheck/$p"
  dotnet build "../$p/$p.csproj" -c Release --artifacts-path "$out" --disable-build-servers -v:q -p:NuGetAudit=false -p:RestoreConfigFile='D:/space pirates/Tests/TradeAudit/NuGet.Config' || exit 1
  dotnet "$out/bin/$p/release/$p.dll" || exit 1
done
```

All builds were isolated under this evidence directory. Full TradeAudit uses its own disposable Flight test directory. No player saves, network, editor or shared builds were used. Concurrent session and Flight changes briefly affected the full suite; the clean rerun passed without local edits to those sources or their tests.
