# Fencing • renderer integration

`Playtest/src/fencing.js` and `Unity/Assets/Scripts/Client/Fencing.cs` are independent presentation modules. Neither registers itself. Keep **one instance per stage**, pass seconds, and call after updating/removing **all** visible crew on every draw, including non-walking views so the previous view can be released. Pass the **displayed** ship (`aboard` when boarding), not necessarily the captain's home ship. Call reset before discarding the stage or replacing a session, even if the next session reuses IDs.

## Three.js — `Playtest/src/stage.js`

```js
import { Fencing } from './fencing.js';
// Ocean constructor, once:
this.fencing = new Fencing();
// Ocean.draw: replace the position loop's old additive Y bob, keep the lerp.
for (const guy of this.people.values()) {
  guy.position.lerp(guy.userData.goal, 1 - Math.exp(-dt * 22));
}
this.fencing.draw(w, s, h, this.people, dt); // before observe() and post.draw()
// Ocean.reset, before clearing people/fleet:
this.fencing.reset();
```

The snapshot's existing room orientation is fine. No second reflection: Three's `-p.x` is already in `guy.position`. If the generic `Debris.sync` particle pass still spawns bursts at `e.at` for personal hits, optionally skip only `(e.kind === 'cutlass' || e.kind === 'bullet') && e.victim` there. Keep cannon signals and audio.

## Unity — `Solar.OrbitalStage`

```csharp
readonly Fencing fencing;                       // field
fencing = new Fencing(kit);                     // in constructor
fencing.Draw(w, s, h, people, dt);              // Characters(), after Cleanup(people)
fencing.Reset();                                // before kit.Dispose() and on session reset
```

All bodies should already share the actual cabin, market or craft transform as parent, **not** a world-space scene root. If converting the old world interpolation, keep the existing `parent` and `local` calculations and use this in `Characters` instead of assigning a world pose:

```csharp
var t = item.transform;
bool changed = t.parent != parent;
if (changed) t.SetParent(parent, false);
t.localPosition = changed || (t.localPosition - local).sqrMagnitude > 25
    ? local : Vector3.Lerp(t.localPosition, local, 1 - Exp(-dt * 25));
t.localRotation = Quaternion.Euler(0, p.room == Room.Gun ? (p.slot % 2 == 0 ? -90 : 90)
    : p.aboard != 0 ? 180 : 0, p.room == Room.Underbelly ? 180 : 0);
```

## Scope and limits

- Boot-origin rotation and bind-relative Y scale simulate footfalls, breathing, blade swing, kick and directional stagger. These are rigid Harbor meshes, not skeletal animation or foot IK. The module never writes body positions, simulation state, model geometry or shared finishes.
- The FX mesh lives under the actors' current parent. Both endpoints are sampled from the posed weapon tip/muzzle and target chest each draw. A rank-zero lookout has no modeled pistol, so its flash starts on the glove. Recalculate sockets if `Art/Harbor/raiders.py` changes.
- Only fresh `cutlass` or `bullet` signals with a nonzero victim and two distinct visible bodies on this layer qualify. Missing bodies (including a lethal hit after the model has been removed) produce no guessed shot. Accept up to seven ticks of delivery delay at 30 Hz, start on receipt, and suppress repeated IDs, including across camera changes. The moving trail and hit flash last up to 0.27 s, with a short follow-through. No new damage, input, timers or audio.
- One reusable batch per active view, capped at 24 live strikes. One WebGL draw; Unity uses one dynamic mesh with three cached HDRP material slots. It is hidden at idle and disposed on view change or reset. Reclaim the Unity mesh by calling `Reset()` before disposing the kit; it is deliberately not appended to `StageKit.Keep` on every camera change.

## Isolated checks from the project root

```text
node --test --test-reporter=spec Tests/Fencing/motion.test.mjs
python -B Tests/Fencing/compile.py
python -B Tests/Fencing/compile.py --cached
node Tests/Fencing/webgl.mjs
```

The first test uses the installed Three.js directly. The Python script invokes local Roslyn with warnings as errors, Unity managed references and pre-existing HDRP references, deletes its temporary DLL, and requires no restore. `--cached` checks just Fencing + StageKit against the existing API snapshot when simulation sources are in flux. Neither invocation runs the Unity editor or builds a game.

The WebGL proof uses the existing Playwright Core, Chrome (`GAME_BROWSER` / `CHROME_BIN`), SwiftShader and Pillow. In-memory routes serve the existing Harbor GLBs and cabin layout. It compares actual framebuffer pixels with/without just the effect at the same pose, checks draw count and reset, then assembles [close and walking-camera samples](../../Evidence/Fencing/contact.jpg) and a [short motion loop](../../Evidence/Fencing/duel.webp). These use isolated fixture signals and preview lighting, not the running game or HDRP. See [verification output](../../Evidence/Fencing/verification.txt). Unity rendering, native shader behavior and the call sites still need the parent stage's integration test.
