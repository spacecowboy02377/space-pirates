# ContractSwitch — solo mode changes

`cd 'D:/space pirates/Tests/ContractSwitch' && DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true dotnet run -c Release --disable-build-servers`

**9/12 passed, exit 1.** The three failures reproduce one Free sail contract lock. `matrix.txt` has the observations and source hashes. Two repeats with `dotnet bin/Release/net8.0/ContractSwitch.dll` produced identical output. `first-run.txt` is the initial two-case probe.

**Shortest repro:** Solo Raid, #02, four hands. O to dock, G for market, walk forward and right to the factor, sign *Take a prize*. Leave while docked; choose Solo Free sail, same #02, and revisit the factor. One ship, 250 cr, no progress, no ore jobs. It also happens signing in Free sail itself. With hull plating and a pressure suit, both refits and 55 cr survived two minutes of Free sail. Trying either hidden ore command returned “Visit the factor with no active contract”.

`Session/Codec.cs:16–24` persists the job per design, not progress. Free sail has no enemy (`Simulation/Watch.cs:8–11`, `Fleet.cs:99`). `Simulation/Population.cs:10–13` permits replacement of this unearned job, but `Session/Panels.cs:158–159` and `Simulation/Exchange.cs:94` both still require no job. Use the existing rule at both boundaries and update `Session/Explain.cs:40`. Do not award, discard or auto-convert on load. No production edits here.

**Scope and escape:** Only contract progression is blocked. Unrelated iron still sold for 84 cr. On all four designs, switching back to Raid, disabling the rival’s drive, boarding, defeating its captain, accepting terms or claiming the bounty, and docking reopened Free sail contracts. Leaving after capture but before docking left 55 cr and the pending job; delivering paid once (390 cr for acceptance, 435 cr for execution). Deliberately damaging the disposable primary restored the earlier job **and** the earlier balance, not a second reward.

No free reward reproduced from a switch, ore/prize abandonment, repeat dock, backup, or private crew. Duplicate solo #02 was refused until release; #05 remained independent. A private host, rejoining crewmate and second #02 captain used separate purses. Both solo files were byte-identical through the private session.

Tests link Simulation and Session except Direct. They drive Instruments and GameSession with real orders, ticks and in-memory peer snapshots. SoloSlot.Load(false), SaveAtPort and Dispose use VoyageFile and fresh per-case directories removed in finally. No game, UI host, external transport or real saves were used.
