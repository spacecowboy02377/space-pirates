# Earth occlusion — offline replay

Run from the project root (local Node, Playtest dependencies and .NET 8 SDK):

```sh
node Tests/Horizon/run.mjs                     # current code: exit 1 reproduces the HUD failures
node Tests/Horizon/run.mjs --proposal          # runtime diff in private copies: exit 0
node Tests/Horizon/run.mjs --proposal --compat # companion test diff + existing regressions: exit 0
```

`Evidence/Horizon/source.json` and `proposal.json` include paired case counts, launch and chart results, per-contract failures and world-space witnesses. Compare `inputSha256` and `sim` before attributing differences to the patch. Failures repeat across frames and clients. `compat.json` records the Parallax, GunDirector and station checks. The runner invokes Roslyn directly, never a project build; it removes its temporary directory in `Evidence/Horizon`. These are CPU camera and draw-call checks at settled poses, not screenshots or GPU/player verification.

## What to change

- `occlusion.patch` (not applied): separate chart selection from sight. Suppress hidden hostile hull health and world-space cues, keep the chart, pilot, rim, route advice and friendly status. Check the muzzle/post to **selected section**, not just hull centre. Check each displayed eye to its displayed target in both clients. No rules or routing changes.
- `parallax.patch` (test-only companion): expose the existing synthetic lens position to `Tag` and require absence of the diamond when blocked. Keep screen-side checks for visible contacts. Without this update the old test lens lacks `transform` and the projection tests assume a marker always exists.

## Reproducible distinctions

- `route-ship`: Y tracking, frame 46. The rival is 2,499.532 m away; Flight's opaque Earth triangles block the camera ray after 385.427 m. Both clients still paint a range marker and trim. Iron, gold and Anchorage show the same defect. A global selection, 600 m radar rim or a contract warning for a guarded destination is **not** a firing solution.
- `boom-968`: the hull line clears at radius 968 m, but the chase camera line reaches 961.468 m. `section-gun-2`: muzzle to hull clears at 968.668 m; muzzle to ion drive reaches 963.974 m. A centre-only check misses both cases.
- Solid Earth is 965 m. `World.Sight` requires a finite segment strictly outside 967 m. At the 1,060 m sailing floor the shortest blocked hull chord is 868.357 m, beyond both mark and launch limits. The moving rival loses focus at set and can be reacquired at rise. A real down-trim laser is removed at 964.985 m with life left. No through-Earth hit was reproduced.

The probe uses shared key bindings and real panel actions, W movement, free/Y cameras, the seven Z zones, four X rounds, lookout and lance, and Tab selection/Enter pilot from antipodal starts. It cross-checks analytic tangent angles, independent segment geometry, native camera/GUI calls, reflected Flight transforms and the actual Flight Earth mesh. Clouds and haze do not define the solid horizon.
