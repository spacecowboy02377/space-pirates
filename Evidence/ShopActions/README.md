# Shop actions — offline .NET 8

Git Bash, no sockets, saves or frontend. Run each command from the test directory for SDK selection. Local NuGet config clears all feeds.

```bash
cd 'D:/space pirates/Tests/ShopActions'
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true DOTNET_NOLOGO=1
dotnet run -c Release -p:UseSharedCompilation=false -p:Before=true  # frozen sources, expected exit 1
dotnet run -c Release -p:UseSharedCompilation=false                 # current shared sources, expect 0 after fixes
```

`before.txt` counts overlapping assertion failures, not separate defects. Both clients treat nonempty row keys as buttons. The frozen `Session/Panels.cs:149–152` leaves unaffordable, reserved-pay and max-tier purchases clickable, as well as every contract after signing. The deckhand sidearm is correctly inactive. Replaying even that stale key gets the same generic `Session/Explain.cs:25` warning as all other buy refusals.

The refusals are intentional. `World.CanFundRefit` measures funding only, not tier/rank/vendor eligibility. The first fitter and a buying captain can spend starting pay; a later captain does not get another purse. A new hand spent 85 on a suit; of 217 left after the iron run and coils, 165 is reserved and only 52 can fund plating (110). The test compares host and snapshot funding, then checks actual balances and levels after each press. The high-balance tier fixture uses an in-memory ledger only.
