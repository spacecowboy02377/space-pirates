# Trigger guard · Fire on the ship you chose

Use a clean copy of Flight and run from the project or developer-kit root. No purchase, microphone, Unity editor, external game service or real save is needed.

### Shared C# controls (.NET 8)

```bat
dotnet run --project Tests\TriggerGuard -c Release --disable-build-servers
```

The tests compile the actual Simulation and Session sources and use in-memory host/guest connections through the production packet codec. `../BroadsideCrew/Battle.cs` creates the players. A remote captain locks a Silk Knife and four crewmates destroy it with their own missiles. The next legal rival is another Silk Knife. The old K row must not spend the captain's 18-second lance; a fresh one must fire at the new ship. The other trials cover host and guest changes of target, watch, area, ammunition, mount and pending or round-trip handoffs. They attempt the old command **before** another `View()` can refresh it. Four unchanged snapshots do not expire a fresh key. Forty cases, four designs.

### Live Windows replay (optional, trusted private network only)

Use your local Playtest dependency set with Chromium or installed Chrome, as for PortProof. A temporary Host match opens a crew listener on a system-assigned port. The three test clients are local. The player control socket uses **127.0.0.1:39494**. Do not overlap the two runs, PortProof or other tests on this port. Use `--stage` with the clean extraction root or a fresh `Builds/Playtest` publish; never a running installation.

```bat
python -B Tests\TriggerGuard\check.py click --stage=Builds/Playtest --private
python -B Tests\TriggerGuard\check.py row --stage=Builds/Playtest --private
```

The host chooses one of two Silk Knives. Hold either the bottom button with the mouse or Space on the focused Gunnery row. While held, the original rival docks. After the replacement appears on the HUD, releasing must send **no command**. A fresh click or refocused row press must send one command, launch one identifiable bolt and inflict one 42-point wound on the new ship. This uses the real client: no injected packets, clock edits or damage flags. The browser run covers **docking**, the C# trials cover **destruction**. Physical Space from flight remains an immediate key-down action.

Each live run prints a fresh `Evidence/TriggerGuard/<gesture>-...` directory. `report.json`, `browser.log`, `shots/watch.json` and the PNGs record the result. Audit the trace without running a server:

```bat
python -B Tests\TriggerGuard\trace.py "path-to-run-directory"
```

`--baseline` checks that the specific accidental shot **did** occur in a recorded 04.2 run. It does not make that old build pass the live replay. The trace digest is a consistency check, not proof of who made a recording.
