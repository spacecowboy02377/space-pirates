# Succession / mutiny QA — new tests

Isolated `net8.0` Release console suite. It compiles the real `Unity/Assets/Scripts/{Simulation,Session}`
sources, drives every order through `GameSession.Receive` (host-authoritative handoff), and asserts on
both the host world and each peer's decoded snapshot. Build/run output is private to this folder
(`bin/`, `obj/`); no package feed, service, Unity or shared project build is used.

```
python -B run.py                 # build once, run all cases twice, write Evidence/Succession/results.txt
python -B run.py coup-7 hold-12  # a subset
```

31 of 35 scenarios pass; 4 fail on `main` and are genuine regressions (below).

## Coverage

| Area | Cases |
| --- | --- |
| Home-crew mutiny, 3–12 hands, hulls 02/05/05/24 rotating | `coup-N`, `hold-N` |
| Loyalist + officer suppression, wounded victor promotion, cross-captaincy, second mutiny | `coup-N` |
| Second captured captain (two prizes, two ex-captains hostile at once) | `two-captives` |
| Prize captain coup under a live flagship order and as a deserter | `coup-ordered`, `coup-deserter` |
| Deserter 20 %, real lance/missile salvo, real surrender, one-shot restore | `victory-boarding`, `victory-fresh`, `loss-rescue`, `loss-relaunch` |
| Standing fleet order vs. boarding, helm abuse | `officer-aboard`, `ordered-aboard`, `OrderedHelm` |
| Firearm rank gate and retained upgrade after demotion | `armed-demotion`, `lookout-hud` |
| Deck restriction and selected-target handling | `selected-deck`, `hold-N` |
| Disconnect during mutiny | `loyal-control`, `hostile-resume` |

Asserted rules: 1 captain (240 HP), ≤2 officers (160 HP), deckhands (120 HP), captain:officer = 1.5,
captain:deckhand = 2; promoted hands keep their HP **fraction**; `Promote` never heals; a captain kill
pays nothing (no `claims`, no cargo); `deserter` survives capture, rescue and relaunch and clears only
on defeating a crewed rival; a mutineer cannot steer or shoot before declaring; no strike crosses a
deck (`Strike` layer test); a hand under a live flagship order cannot brake/course/move the helm;
`accept`/`execute` need the issuer's own living boarder.

## Regressions

### 1. Reconnect pardons a mutineer and hands the ship to a loyal deckhand — `hostile-resume`

`Watch.cs:40` (`Leave`) clears `p.rebel` when a connection drops; `GameSession.cs:75-78` restores the
same `Hand` on resume without touching `rebel`, and `HandOver` (`Watch.cs:47`) filters `!q.rebel`.

Repro: 4-human crew, two hostile officers, one loyal deckhand; hostile officer 1 disconnects and
resumes with its 90 s ticket; the captain disconnects.

```
PASS loyal-control: resumed=False officerRebel=True captain=#5 loyal=#5 ...
FAIL hostile-resume: resumed=True  officerRebel=False captain=#3 loyal=#5 officer=#3
```

Expected `captain=#5` (loyal deckhand) and `officerRebel=True`. Observed: the mutiny evaporates, the
loyal deckhand is passed over, and the mutineer takes the helm without a kill — the exact outcome
`PrizeAudit.rebel-succession` forbids when the same crew stays connected.

Fix: keep allegiance across a disconnect, not the connection.
```csharp
// Watch.Leave
p.wasRebel = p.rebel;            // new [NonSerialized] bool on Hand, mirroring wasDeserter
p.rebel = false;
// GameSession.WelcomePeer, resume branch (after h = former.hand)
h.rebel = h.wasRebel; h.wasRebel = false;
```
`HandOver`/`Enlist` already skip rebels, so the mutineer keeps their threat and the loyalist wins.
Clear `wasRebel` where a new life starts (`Rescue`, `RespawnTick`), as `wasDeserter` is.

### 2. Selected target is silently swapped for another enemy on the deck — `selected-deck`

`Instruments.cs:127` falls back to `victims.FirstOrDefault()` when the picked enemy is not on the
player's deck; `Telemetry.cs:47` shows a duel readout for that pick. The panel therefore offers
"Sidearm" aimed at #1 while the shot lands on the nearest reachable loyalist.

```
FAIL selected-deck: HUD=Skipper / 240 HP / Helm selected=#1 captainHP=240 loyalHP=128 cooldown=0.58
```
(32 HP of a 160 HP loyal officer gone, captain untouched.)

Fix: refuse instead of retargeting.
```csharp
var p = victims.FirstOrDefault(q => q.id == pick);
if (p == null) { game.Warn("Target on another deck • 2 below / 3 above"); return; }
```
and order the readout so the shown foe is the one `Strike` can reach:
`Enemies().OrderBy(q => World.Layer(q) != World.Layer(H)).ThenBy(q => q.id != pick)`.

### 3. Panel offers "Sidearm" to a deckhand who cannot fire it — `lookout-hud`

`Panels.cs:72` and `Instruments.cs:186-187` gate the row on `H.rank>0 || H.room==Room.Lookout`, but
`Strike` (`Prize.cs:75`) also requires the target to be a boarder on the shooter's own ship. The row
is a dead control: `Attack` calls `Strike`, gets `false`, and surfaces no message.

```
FAIL lookout-hud: rank=Deckhand room=Windscreen watch enemy=mutineer secondary=sidearm offersSidearm=True HP=160
```

Fix: one predicate used by both the rule and the UI.
```csharp
public static bool Armed(Hand h, Hand b) => h.rank > 0 || h.room == Room.Lookout && b.aboard == h.ship;
```
`Strike` keeps it as its gate; the rows test `Enemies().Any(q => World.Armed(H, q))`.

### 4. A deserter stays at −20 % after really destroying a crewed rival — `victory-recrewed`

`Prize.cs:127-131` clears `winner.deserter` only inside `if(first)`, where `first` is keyed on the
**victim hull** (`victim.settled`, `[NonSerialized]`). A hull that was captured, appointed and then
sunk by a second crew has already been settled, so the documented rule ("−20 % until that ship defeats
a rival", `Field-guide.md:40`, `Instruments.cs:167`) never fires.

Repro: capture rival A (appoint a captain), capture rival B (appoint a captain), break away with B's
captain, return, destroy a *fresh* 3-hand rival with a lance + 3 missiles in one tick.

```
FAIL victory-recrewed: victim=#40 mode=Split humans=3 killer=#36 claims=0 cargo=0 power=0.80
PASS victory-fresh:    victim=#40 mode=Split humans=3 killer=#36 claims=1 cargo=26 power=1.00
```
Same target, same shot: only the prior capture of that hull differs. `claims=0` is correct for a
re-settled hull; `power=0.80` is not.

Fix: separate the one-time bounty from the penalty.
```csharp
if(first){ winner.claims++; foreach(...contract==3) h.progress++; }
winner.deserter = false;                 // any crewed defeat restores the crew
```
`Reward` already rejects faction allies, lost hulls and `Count(victim.id)==0`, so this cannot be farmed
by shooting empty prizes, and `claims`/`+105`/contract progress stay one-shot.

## Passed behaviour worth keeping

- 22 of 22 home-crew cases (3–12 hands): captain 240 / officer 160 / deckhand 120, 1.5 and 2.0 ratios
  hold after every promotion, a wounded victor is promoted at its exact fraction (69.6 of 160 → 26.6
  of 240 at crew 3, 48 → 5 at crew ≥4), a coalition's last blow lands from the lowest rank still
  standing, and both a deposed captain and a former officer are barred from helm, course and brake
  with no `axes` leak (`OrderedHelm`).
- `two-captives`: two ex-captains hostile simultaneously; the second lands the final blow from a
  lookout; flag captain keeps 41.6 HP; both keep their own `claims` ledger; the promoted escort is
  **nominated by the new flagship captain**, not the old one.
- `coup-ordered/deserter`: a prize captain's death does not erase the flagship order (it resumes at
  `nav=6`), a mutiny on a deserter ship still costs 20 % damage (28.8 lance, 24.8 missiles), and no
  kill inside one's own crew pays a claim.
- `loss-rescue`/`loss-relaunch`: deserter status survives the rescue skiff and relaunch, and only a
  win under the **new** ship ID restores power.
- `armed-demotion`: the ex-captain keeps a bought gun tier after demotion (56.544 damage) — legal, and
  the panel does not let a deckhand buy one (250 cr untouched).
- Observation, not a defect: a prize captain who boards a second enemy pauses the escort's standing
  order (2.0 m progress in 35 s) because only a captain may hold a course; the order is preserved and
  resumes on return (`nav=6`).
