# Station handoff findings · task 49

[Linked baseline](red.log): **6/12 passed**. [Isolated candidate](candidate.log): **12/12 passed**. Both used the same 25-source and suite fingerprints, runtime 8.0.21, one logical CPU and zero build warnings/errors. The [candidate patch](../../Tests/StationRace/candidate.patch) is not installed. [Replay instructions](../../Tests/StationRace/README.md).

## What held up on the unchanged game

- **No duplicate occupation or delayed grant** in 24 paired E contests, 72 three-way arrival permutations or 24 release/claim orderings. First valid arrival won. A refused transfer kept the previous station; the loser had to retry after release. An older snapshot did not undo the handoff. Both aft lookout pads remained reachable.
- **All twelve physical posts worked together** on 02, 05, 10 and 24. With the captain off the helm, separate operators fired eight batteries and four lookout weapons from 12 distinct origins. All peers saw the twelve bolts and magazine change. An attempted occupied rotation failed safely; E release, full rotation and return to the helm succeeded.
- **Live combat handoff**, four humans and four bots: an AI broadside drew real counterfire. Iris beat Noor to a bot-held gun, fired, and left via E. Noor took the battery; Pax covered the lookout. Aster disconnected from watch while Iris was placing a tool. Iris inherited the helm and released the installation; Aster resumed as officer without evicting Pax or reclaiming command. Two routed humans produced one installer. After cancellation, a bot deployed the seal and a human restored the exterior. Snapshots show hull 91 → 100 while still combat-locked. This is a deterministic in-process session test, not a live transport or rendering test.

## Six failing contracts and the isolated changes

| Case | Observed without changes | Candidate behavior |
|---|---|---|
| `quick-entry` | 4/5 retried the first occupied post despite vacancies. K offered Take/Next lookout with all four human-held. | Search the selected broadside or watch ring; report full instead of offering an impossible choice. |
| `cycle` | From every starting post, a human on the next index stalled four presses despite a free alternative. Exact selection worked. | Skip non-relievable posts without changing sides or redirecting explicit requests. |
| `occupied-E` | All 12 freshly replicated occupied pads still advertised E; every attempt was refused. | Hide the blocked nearest action without redirecting E to a neighbouring pad. |
| `occupied-panel` | All 12 human-held rows named the occupant but still supplied a guaranteed-denied action. | Keep the name; remove only the unavailable action. Free and AI-held stations remain selectable. |
| `stale-exit` | Switching gun ↔ lookout then pressing E on the previous frame released the new role in all eight same-index directions. | Tag unmount with the originating room in `Order.k` and validate it at the host. |
| `late-repair` | An on-site E claim beat the routed commands. Across four hulls, eight refused attempts still ejected the gunner/lookout: `room` succeeded before `patch` was denied. | Submit one routed `patch` (`Order.m=1`); host checks the socket before leaving the post. |

The panel and shortcut checks are usability contracts, not evidence that the server granted an occupied seat. Routing still permits hands to walk toward one free socket until an installer claims it; it does not change AI priority. The candidate touches copies of `Simulation/{Navigation,WalkUp}.cs` and `Session/{Instruments,Panels}.cs`. It retains the wire shape and accepts legacy untagged exits; protection from ambiguous E and split repair orders requires the updated command presenter as well as the host. Mixed-version clients were not tested.
