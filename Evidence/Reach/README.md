# Repair reachability and life support

Run from the game root with Git Bash and .NET 8:

```sh
bash Tests/Reach/run.sh                         # focused checks
bash Tests/Reach/run.sh --mesh --evidence       # full surface sweep and CSVs
bash Tests/Reach/run.sh --rules                 # also run isolated linked gameplay tests
```

The runner limits .NET to one logical processor and uses a private CLI home, project outputs and compiler process under `Tests/Reach`. It does not start either player, open a listener, launch Unity or use save files. `--rules` links the original test sources, not their build outputs. FrameTime runs only its original `Life` method at each kit tier, not its web or wall-clock harness.

## Reach

- `run.txt`: 103,463 contacts across 65 mesh groups on 02 Keelwing, 05 Silk Knife, 10 Shearwater and 24 Secondhand Ghost, including 2,272 contacts on the four lower wings. All 343,892 human and watch deployments in that sweep completed. The largest measured placement gap was 1.099999 m (strict limit 1.1 m). No out-of-reach outlet reproduced, so the deck clamps, cabin and keel access rules were left alone.
- `sites.csv`: 459 distinct landmark and mesh-extreme cases with local impact and service coordinates. These include walk-up prompts, both sides, forecastle and stern, drive louvres and crawlway access. They are a separate sample, not extra unique hits to add to the mesh count.
- Mesh cases inject actual shipped vertices and face centroids into `World.Hit` for structural shells, keel, drives and curtains. These test where a worker can deploy, not whether a shot could strike every vertex. The independent 152-impact live-fire pass uses commands, launch positions and actual ballistics. The opposite-corner check walks 48 long routes.

## Timing and takeover

`oxygen.csv` samples authoritative state and checks it against decoded snapshots. `elapsed_ticks` starts when the wearer goes outside; `world_frame`, `install` and `done` are absolute match ticks. The basic suit was empty a tick late before the fix. Now tick 899 has one tick of air, 900 is empty at 240 HP, and 901 is the first damage tick. The 35/40/45 s suits empty at 1050/1200/1350. One cabin tick buys ten outside ticks; a refill does not heal damage.

On the basic-suit run the watch began placing at 18, let go at 108 and sealed at 558. A robot keeps its installation stamp for the ship log, but no longer owns the worker. Underbelly checks cover handoff on the last protected tick, death just after launch and death on the deployment tick. Death on that tick cancels placement; relief must start from zero. Ship reserve still drains before a seal; cabin pressure recovery does not replenish reserve gas.

Docking now releases an approach immediately. A local E claim also releases competing routes to that wound in the same frame, so the other hand can select another repair. Existing interruption, disconnect, reconnect and autonomous completion checks still pass.

`controls.txt` records the pre-fix result, individual fault injections in temporary copies and the positive control. `rules.txt` records the linked rules runs, including the command-driven boarding drills and one simulated hour. The tests exercise shared C# gameplay logic, not rendering, wall time or a packaged player.
