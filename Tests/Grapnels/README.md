# Grapnels — caller contract

One per stage, not per ship or hand. Draw **every** stage frame, even after a return or room change. `s` is the viewed/occupied vessel (`World.On(h)`), not necessarily the hand's home ship. Resolve the live, interpolated craft root by ship ID after the fleet has been posed and pruned. Missing/hidden roots suppress the pair. Leaving the resolver unset is for snapshot-only tests.

## Unity — `Client/OrbitalStage.cs`

```cs
// Field
readonly Grapnels grapnels;
// Inside the OrbitalStage constructor
grapnels=new Grapnels(kit){Resolve=id=>fleet.TryGetValue(id,out var boat)?boat.root:null};
```

In `Characters` immediately after `fencing.Draw`, call `grapnels.Draw(w,s,h,dt);` once. In `Dispose`, call `grapnels.Reset();` before fleet and kit disposal. The kit owns the mesh and root.

## Flight — `Playtest/src/stage.js`

```js
import {Grapnels} from './grapnels.js';
// Ocean constructor, after scene and fleet
this.grapnels=new Grapnels(this.scene);
this.grapnels.resolve=id=>this.fleet.get(id)?.root;
// Ocean.draw, after the Vessel.frame loop, alongside fencing, before post.draw
this.grapnels.draw(w,s,h,dt);
// Ocean.reset, before clearing the fleet
this.grapnels.reset();
```

A surrender offer alone does not release a live crossing. The last hand returning, acceptance, execution, expired terms or loss of boardability clears it on the first observed frame. Never key visibility only to ship mode, an alarm or a button event. Reset on stage teardown/replacement, not per snapshot.

## Offline checks from project root (existing references and dependencies)

```sh
dotnet build Tests/Grapnels/Check.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet Tests/Grapnels/bin/Release/net8.0/Check.dll
node Tests/Grapnels/check.mjs
node Tests/Grapnels/parity.mjs
python -B Tests/Grapnels/clearance.py
python -B Tests/Grapnels/pixels.py
```

`parity.mjs` compares both geometry builders against real `World.Act`/`Step` snapshots, including an entire surrender timeout. `pixels.py` reads the existing `Evidence/Grapnels` captures; it does not render new images. The isolated .NET project tests managed geometry with Unity references, not a running Unity player.
