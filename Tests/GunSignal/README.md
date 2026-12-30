# Gunnery · passing the order

At the helm select a sailing rival and a section. Press **F** when it reads **Order volley**. Hired guns can fire as soon as they bear. A player at a battery or lookout sees the hull number and section, but retains their own lock. **K → Match #…** copies only the hull and section. If it already says **Matched**, skip this step. Close K, check the arc, range and reload, and use **Space** for each shot. **L** at a lookout still screens fire. Read the current labels: at a battery **F** changes rounds. On the same target the captain can press **F** for **Hold fire**. It withdraws the order, not other players' controls or ordnance in flight. Call a ceasefire too.

## Shared logic · no network or Unity

From the project root with the .NET 8 SDK available:

```bat
dotnet run --project Tests\GunSignal -c Release --disable-build-servers
```

`Trial.cs` links [Battle.cs](../BroadsideCrew/Battle.cs) to run the real captain, hand and enemy sessions through the game codec, replacing only the socket. Exercise all four designs and crews of 3, 4, 6 and 12. Check two rival hulls of the same design, manual battery fire, lookout marking and screening, a mismatched local dial, all seven sections, invalid arcs, stale buttons, hostile boarders and an actual host giving orders to a guest. Client-only fault probes deliberately edit the receiver's copy, not the authority. Counts include assertions about each received frame. No control in this suite sets the authority's focus, spawns a bolt or applies damage directly.

## Windows Flight · optional private battle

**Only on a trusted network.** This opens a temporary match on an OS-assigned TCP port, as a real host would. No public server, tunnels or accounts are required. Do not run alongside PortProof or BattleRead. Use the same prerequisites as [PortProof](../PortProof/README.md) and an unplayed Windows build. Change the path if using an extracted ZIP. `crew.mjs` is a harness entry point, not a standalone script to run against an open game.

```bat
python -B Tests\GunSignal\check.py --stage=Builds/Playtest --private
```

The launcher copies only the player files, uses a temporary profile and saves, owns port 39494 and shuts down its child processes. Four separate browser contexts join on 127.0.0.1. No microphone permission is requested. The observer records only game actions, not setup data. It checks keyboard withdrawal under a held Space, keyboard and pointer acceptance of a second signal, all-human silence until an explicit shot, and the rival's actual wound. Look for `report.json`, browser log, screenshots and `shots/watch.json` in a fresh folder under `Evidence/GunSignal/`. This is neither internet latency testing nor a native Unity run.
