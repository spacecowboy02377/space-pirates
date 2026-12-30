# Vanelight · Flight wind and shot cues

**Keep the signs. Fix the readout.** The bow-up radar shows where the wind is going. The gun sight shows where the projectile drifts relative to the target view. Looking astern, left and right can disagree. The original [Wind & shot](../../Docs/Fire-control.html) rule is correct: follow Lead, oppose Wind, starting at zero trim. It does not tell the player to count key presses.

[Before and after, native HUD crops](comparison.png) · [Isolated candidate](../../Tests/Vanelight/candidate.patch) · [Replay instructions](../../Tests/Vanelight/README.md) · [Machine summary](summary.json)

## What the controls showed

* **Steering:** SOL by itself gives no side. The stock mint radar vane pointed correctly but F1 did not explain it. With the bow in strong crosswind, [north, press A](candidate/north-helm.png) changed SOL from −2 [to +24](candidate/north-turn-2.png); [south, press D](candidate/south-helm.png) changed it from +1 [to +25](candidate/south-turn-2.png). Both were nine-tick manual turns toward flow, not an instruction to abandon a plotted course. Both wind directions were tested on each side of the equator.
* **Shooting:** K measures drift and residual lead in metres. Stock Flight reports arrow input as bare percentages. At 268 m, the same controls produced the same launches and reticle movements on both builds. The difference is whether the player can read how far to trim.

| Crossing | Sight at release | Stock AIM | Candidate AIM | From centre / after trim |
|---|---|---|---|---|
| North | Wind L12m U10m · Lead R15m | [47, −17](current/north-aim.png) | [R27M D10M](candidate/north-aim.png) | Miss / contact |
| South | Wind R11m D10m · Lead L15m | [−43, 17](current/south-aim.png) | [L26M U10M](candidate/south-aim.png) | Miss / contact |

For these two runs the driver knew the input scale. **Two more runs used only visible labels** to choose arrows and stop. In [one northern](candidate/aft-48-aim.png) and [one southern](candidate/aft-53-aim.png) aft crossing it took five 100 ms nudges per ship to get within 3 m per axis. Each shot made contact; its matched Backspace control missed. Stock stopped at the first nudge because AIM gave no metre feedback. These are paired examples, not evidence of a higher player hit rate.

* **First Watch:** on the solo Raid, the [normal tutorial](current/first-watch.png) occupies the sight advice line. The candidate keeps that instruction and points to [K for the live sight](candidate/first-watch-K.png). It adds [F1 wind](candidate/guide.png) and [trim](candidate/guide-trim.png) guidance, [missile caution](candidate/guided.png) and a short Field-guide example. It does not change the interactive training card. [Changing section](candidate/zone-aim.png) uses the selected muzzle-to-section distance, not the lock range. Leaving the sight falls back to labelled percentages. AIM is the trim added before launch, **not** predicted impact.
* **Minimum size:** [800×500 helm](candidate/compact-800-helm.png) wraps speed to a second line; [gun controls](candidate/compact-800-aim.png) remain clear. Also ran 1024×768 and 1280×720. The clock is stepped; the FPS text is not a benchmark.

## Cross-checks and limits

* The [original card](candidate/card.png) reproduced 576 K labels and suggested corrections plus 1,152 recorded trajectories against the current rules. The browser checked both display modes for every lesson. Its default example correctly gives 34 m right, 5 m up. No change to that card is warranted.
* 248 moving formations across four hulls, both hemispheres, marked/unmarked, four rounds and lance: 496 rudder checks and 2,480 centred/trimmed pairs per build. In 640 cases bow and sight lateral flow opposed each other; all were aft bearings. For untrimmed misses with a correction of at least 3 m, the only contrary offsets greater than 3 m were 48 guided missiles at 375–380 m. Their first pass and displayed flight time agreed with the cue; they later turned back. No reversed vertical cue met this threshold. No reason to flip a sign or alter guidance.
* [Current](current/crossings.jsonl) and [candidate](candidate/crossings.jsonl) shots were byte-identical. The existing GunDirector and ArcSafety controls passed on both. [Current HUD checks](current/screen.json) flagged 17 missing-cue assertions, including repeated scenarios, not 17 distinct bugs; [candidate](candidate/screen.json) had none. No browser errors. The input manifests show no source drift.
* **Handoff only.** No shared source, doc or existing test was edited. Review the patch's three Session hunks alongside the Flight HUD and Field-guide hunks; the new `trimMetres` field supplies the precise input scale. The replay uses real C# sessions and the current browser client over isolated pipes. No Unity Editor, native screen, live transport, save, microphone or player profile was used. Native layout and packaged transport remain unverified.
