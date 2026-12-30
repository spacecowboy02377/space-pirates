# Solar curtain integration — full-detail hulls only

This is a presentation layer. Keep the SCF2 / GLB templates, crew, collision surfaces, reticle and world clock unchanged. The full model must still have identity-local `ForeSail` / `AftSail` parents and both original `Curtain_*` skins. Do **not** spin the entire intact sail root for wind. Keep the existing wreck split transforms.

## Unity — `OrbitalStage.Craft` and `OrbitalStage.Draw`

* Keep `readonly SailDamage tears;` and `Wound(b) => tears.Point(b);`. Add `readonly CanvasWind canvasWind;`. On a **new full-detail root**, immediately after `tears = new SailDamage(root);` and before applying any cuts, construct `canvasWind = new CanvasWind(root, tears);`. It must see the untouched template.
* Add a trailing `float metres` to `Craft.Draw`. In `OrbitalStage.Draw` compute `float metres = a == s ? 0f : V.Distance(a.p, s.p);` once per craft (`s` is the viewed/boarded ship). Reuse it for the current visibility check and pass it after `deck`. Keep existing visibility and horizon gates.
* In the visible full-detail path **replace**, don't supplement, `tears.Apply(w,s.id);` with `canvasWind.Update(w, s, onDeck ? float.PositiveInfinity : metres, dt);`. Remove the intact `sail` sinusoid / pitch: use `float sail = i < 5 || s.mode != Mode.Split ? 0f : Sin(w.Time()*1.8f+i)*.8f+s.pitch*2;` if retaining it for split only. Leave the original `split` offset and rotation terms.
* On destruction: `canvasWind.Dispose(); tears.Dispose();` **before** destroying the root. `CanvasWind` never owns or disposes `tears`.

## Flight — `ships.js` / `stage.js`

* `import {CanvasWind} from './canvas-wind.js';` In `Vessel` on the full-detail clone, after `this.damage = new Damage(this.root,this.sections);` construct `this.canvasWind = new CanvasWind(this.model,this.damage);`. Use **model**, not the sky scene. Keep `this.damage` for `Debris`, repair tools and material disposal.
* Add a trailing `range=local?0:Infinity` to `Vessel.frame(w,dt,hidden,overhead,local,range=local?0:Infinity)`. At the `Ocean.draw` call site pass `id === s.id ? 0 : t.next.distanceTo(this.fleet.get(s.id).next)` after `local` (or the equivalent existing snapshot distance). Both `next` vectors are reflected already. Do not measure from the world origin or mix coordinate systems.
* Remove `if(k>=5&&!split)part.rotateX(...)`. Leave the split branch alone. Replace `this.damage.update(w,a.id);` with `this.canvasWind.update(w,a,overhead ? Infinity : range,dt);`. This call still updates the shader's inverse ship matrix and lets `Damage` select its anchor on the clean GLB. Do not also call `damage.update` against gusted vertices.
* On disposal: `this.canvasWind.dispose(); this.damage.dispose();` before dropping the model. Each private geometry is disposed once; template materials and buffers are not touched.

## LOD, culling and timing contract

* For a separate reduced-detail root **do not construct either cloth controller on that proxy**. Keep its existing static/damage-only path. When detaching a retained near root, pass `float.PositiveInfinity` / `Infinity` to the near controller once **before** changing mesh bindings, then skip it while that root is hidden. If a full mesh remains visible with animation disabled, keep calling with infinity so ordinary tears/repairs and shader transforms stay current. If replacing or pooling the actual model, dispose the old pair in the order above and construct a new pair on the fresh full model; never redirect a controller to a different ship/root. Re-enter using the current snapshot. Simple hidden-frame early returns cost no updates.
* Full pressure through 100 m, smooth fade to zero at 180 m. From 180 to 220 m only the unanimated source (including its tears) is displayed; a warm copy prevents allocation jitter. Beyond 220 m, on infinity or a lost ship, private cloth geometry is released. Deck/boarding masking should pass infinity. A nearby low-detail proxy must still opt out, even within 100 m.
* `dt` is the per-render **seconds**, passed once per visible draw. The optional three-argument call locks to packet frames. With `dt`, once the previous packet gap establishes sparse delivery, the current observation can supply at most two extra 30 Hz cloth poses. A long render samples once, never catches up in a loop; a stalled packet stops. A fresh observation, same-frame cut or repair wins immediately. Use `dt=0` while explicitly paused.
* Unity's normal solve uses the clean front topology. Its live render mesh clones the current `SailDamage` index cut, never the template in place, so a hole cannot heal on a gust. Flight preserves indices and the existing fragment-discard material. Both pin the worst-case ragged rim plus incident triangle reach, and keep reverse skins coincident. The native triangle cut and shader outline are intentionally **not** pixel-identical.

`Tools/CanvasWind/unity_preview.py` compiles isolated copies of the proposed call sites. `Tests/CanvasWind/render.mjs` injects the Flight changes in memory if not yet wired. Neither writes parent files. See `Tests/CanvasWind/README.md` for verification.
