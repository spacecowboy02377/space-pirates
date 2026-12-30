# PrizeWatch — fleet orders in port (04.3 freeze)

**Verdict:** one reproducible defect found and fixed in isolation. A ship that captures a
prize and then berths at Anchorage cannot appoint the prize captain (or recall, order or
release the prize, or desert) even though the crew panel keeps drawing those rows; the
refusal blames the chosen crewmate instead of the berth. Everything else in the
capture → appoint → break-away path behaved correctly at 3–12 human berths, at the
twelve-hull limit, with two human officers and a human-backed guest rival.

## What is frozen

* `Evidence/PrizeWatch/frozen/` — the 26 game sources copied from the shipped
  `Builds/Milestones/Solar-Cutthroats-04-3-developer.zip`
  (`sha256 08a6e7b675788c7f7b92e49673094ef5495f823cb2247af762210c0b6297232b`).
  All 26 are byte-identical to that kit; `Evidence/PrizeWatch/inputs.sha256` is the manifest.
* Test fixtures in the working tree are **newer** than the kit, so they are not part of the
  freeze; they are only reused as extra regression runs in `Evidence/PrizeWatch/reuse/`.
* Five files changed on disk *after* the freeze (another workstream is editing 04.3):
  `Session/Explain.cs`, `Session/GameSession.cs`, `Session/Instruments.cs`,
  `Session/Telemetry.cs`, `Simulation/Guns.cs`. Hashes are recorded in
  `Evidence/PrizeWatch/inputs.txt`. Nothing here reads or writes them; the frozen copies
  stay authoritative and `Simulation/Prize.cs` (the file patched) did not drift.

## The defect

`Unity/Assets/Scripts/Simulation/Prize.cs:30-31`

```csharp
partial void PartyOrder(Hand h,Ship s,Order o,ref bool accepted){
    if(s.docked||s.Lost())return;          // every party/fleet order dies in port
```

`Session/Panels.cs:139-149` draws the fleet rows with no port check — `Promote Pn X / Give
prize`, `Flag: #n`, `Order #n`, `Release helm #n`, `Desert fleet` — and
`Session/Instruments.cs:135` (`Prize(t)`) has no dock check either. Pressing the offered
row reaches `Simulation/Prize.cs`, is dropped by the guard, and comes back as
`Select a living loyal crew member and a captured prize`, which is false: both were valid.

The guide (`Docs/Field-guide.md`, Damage and boarding) describes the flow as *capture →
select the prize on the chart → appoint in J*, and docking is the natural step in between
(`O docks … pays your crew its shares`). Nothing says a captain has to be at sea to name a
prize captain, recall her, or release her helm — and the prize's 90-second claim window
(`claimUntil`, `Simulation/Prize.cs:194`) keeps running while the flagship is berthing.

### Proof (frozen sources, real shared sessions)

`Tests/PrizeWatch` drives one host `GameSession` plus seven guest sessions over the
in-process transport that `Session/Direct.cs` feeds from `Message`; orders go through
`Instruments.Press` against the panel rows the player sees, and every assertion also
compares the full `Codec` snapshot on every guest.

```
$ cd Tests/PrizeWatch && dotnet build PrizeWatch.csproj -c Release && dotnet bin/Release/net8.0/PrizeWatch.dll
=== docked-appointment
  accepted prize #39 grantor=1 crew=0
  docked at Anchorage with the prize still unappointed
  J rows: tab:8='Voyage log' | appoint:2:39='Promote P2 Birch' | target:39='Flag: #39 Shearwa.' |
          ='ELIGIBLE FOR COMMAND' | pick:2='P2 Birch' | pick:3='P3 Cedar' | ...
FAIL docked-appointment: Ash appoint:2:39 denied: Select a living loyal crew member and a captured prize
```

## The patch

`Tests/PrizeWatch/patch/Prize.cs` — frozen `Prize.cs` with two hunks
(`Evidence/PrizeWatch/prize-docked-orders.patch`):

```diff
-            if(s.docked||s.Lost())return;
+            if(s.Lost())return;
+            // Fleet management stays available in port; boarding, strikes and settlements do not.
+            bool fleet=o.op=="appoint"||o.op=="command"||o.op=="release"||o.op=="break";
+            if(s.docked&&!fleet)return;
...
-                t.mode=Mode.Sailing;t.leader=s.Faction();t.grantor=0;t.order=t.nav=s.id;...
+                // A prize whose captain is named in port cannot follow a docked flagship.
+                t.mode=Mode.Sailing;t.leader=s.Faction();t.grantor=0;t.order=t.nav=s.docked?0:s.id;...
```

Why this shape:

* The guard was doing two jobs. Boarding, strikes, surrenders and settlements genuinely
  need a ship at sea (and are refused for other reasons too — re-proved in the test);
  naming a prize captain, ordering her, releasing her helm and deserting are fleet
  management and are the rows the panel offers in port.
* A prize appointed in port must not be handed `order = docked flagship`, because
  `Simulation/Navigation.cs:213` drops a course whose destination cannot be resolved and
  the ship would sit dead. She joins the fleet with no standing order and is immediately
  steerable by her own captain — asserted in the test.
* At sea the new expressions are exactly the old ones (`s.docked` is false), so nothing
  changes for the undocked path.

## Tests

`Tests/PrizeWatch` (8 cases, `python -B Tests/PrizeWatch/run.py` runs both configurations):

| case | what it pins |
|---|---|
| `capture-appoint-break` | 3 human berths: real lance disable → board → human rival yields → accept → appoint a human officer → deny her steering under orders → `Release helm` → she sails → `break` (20 % power, hostile, deserter warning, flagship keeps 100 %) → destroy a crewed hostile → penalty clears, one claim |
| `capture-appoint-break-full` | same at 12 human berths (accept refused at 12 + 1, bounty path, then appointment) |
| `accept-at-full-roster` | 12 human berths accept a bots-only prize crew, exactly 12 humans kept, no relief eviction |
| `capture-matrix` | 3…12 human berths × accept/bounty: `RequiredBerths` decision, offer-vs-`rescueHull` agreement, appointment, refusal of a second appointment, break-away penalty, rank/berth bounds after every step |
| `vessel-limit` | 12 hulls: a defeated human crew's hull is reserved and recycled to them (13th join refused, 12 hulls kept), while a bots-only prize is still appointable and can break away |
| `flagship-loss` | appointed prize survives the flagship's loss as an independent, steerable hull with no debuff leak; the unappointed prize's fate is recorded |
| `guest-authority` | guest officer refused appointment/breakaway/commands/helm; captain's own break row present |
| `docked-appointment` | the regression: in port the offered rows are accepted, the prize is steerable at once, negative controls (board/yield/accept/execute/mutiny) still refused with reasons |

Every case holds two human officers, a human-backed rival guest, and a full snapshot
comparison on every connected guest.

## Results

| run | baseline (frozen 04.3) | patched `Prize.cs` |
|---|---|---|
| `Tests/PrizeWatch` | 7/8, exit 1 — only `docked-appointment` fails | 8/8, exit 0 |
| `PrizeAudit` (43 cases) | 43/43 | 43/43, identical stdout |
| `ThreeFlags` (12) | 12/12 | 12/12, identical stdout |
| `Succession` (35) | 35/35 | 35/35, identical stdout |
| `ChainOfCommand` (8) | 6/8 | 6/8, identical stdout |

The last four were compiled from the frozen sources with the fixture sources and run twice
(`base` = frozen `Prize.cs`, `patch` = candidate); logs in `Evidence/PrizeWatch/reuse/`.
`ChainOfCommand`'s two failures (`journey`, `officer-cut`, both "forced return left an
absent, walking or steering customer") are on the frozen snapshot and identical with and
without the patch: they come from running the newer fixture against 04.3 sources, not from
this change. They are reported, not fixed here.

## Not patched (observed, judged deliberate)

`Simulation/Prize.cs:144-152` scuttles an **unappointed** prize the instant its grantor is
lost: `t.mode=Mode.Drifting; t.air=0`, and `Simulation/Damage.cs:93` then loses the hull on
the next life-support tick ("ran out of air"). `flagship-loss` records it: an intact prize
with 2 699 ticks of claim window left is gone three seconds after the flagship breaks up.
The `air=0` is treated as intentional garbage collection — an ownerless, crewless hull can
never be boarded into surrender, so it would otherwise hold one of the twelve hull slots
forever — so no behaviour was changed. If the owner wants the claim to survive the
flagship (for example, passing the grant to the relaunched hull), that is a design call,
and `flagship-loss` is the test to turn red for it.

## Files

* `Tests/PrizeWatch/{PrizeWatch.csproj,global.json,NuGet.Config,Program.cs,Match.cs,Suite.cs,Scenarios.cs}`
  — the harness (frozen inputs only, `obj/`, `bin/` inside this directory).
* `Tests/PrizeWatch/patch/{Prize.cs,PrizeWatch.Patch.csproj}` — the candidate, same frozen
  inputs with `Simulation/Prize.cs` replaced.
* `Tests/PrizeWatch/run.py` — the rerun: checks the freeze manifest, builds and runs both,
  requires the baseline to fail exactly `docked-appointment` and the patch to pass all 8.
* `Tests/PrizeWatch/reuse/<Fixture>/*.csproj` — the four fixture comparisons.
* `Evidence/PrizeWatch/{frozen/, inputs.sha256, inputs.txt, baseline.log, patched.log,
  prize-docked-orders.patch, reuse/}` — evidence; nothing outside these two directories was
  written.
