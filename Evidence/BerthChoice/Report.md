# BerthChoice • guest-side numbered joins, Stage-M (69)

**An explicit correction can put the player back on the wrong ship.** Drift chose #1 by mistake, used **Esc → Leave voyage**, entered **38** and pressed **Join voyage**. The captain received `join:38` at frame 1004. Flight silently seated the same hand, 25, on **#1** as an officer. A new tab in the same browser profile reached **#38** without restarting either process or the match, but as **a new deckhand (27)**. The old officer was still held by Relief on #1. This is a way to change destinations, **not** a way to transfer a character, rank or equipment.

[Requested #38](run-2RdyMN/17-correction.jpg) · [Returned to #1](run-2RdyMN/18-correction-result.jpg) · [New tab reached #38](run-2RdyMN/19-new-tab.jpg) · [Evidence overview](Overview.png) · [Machine-readable observations](run-2RdyMN/report.json)

## Recovery a guest can use today

1. Choose **Join crew**. Enter callsign, host address, private code and TCP port. Under **Berth** choose **Join by ship number**. The field defaults to **1**. Replace it with the current digits **after `#` on the captain’s HUD**. A design card marked `24` is not an invitation to ship #24. Selecting a card does not pick an existing ship.
2. After **No open berth**, stay in the same tab. The form, code and number survive; the controls remain usable. Ask the captain for the current number and whether there is a free place. After a capture, wait for an actual captain to be appointed. After a loss, ask the surviving crew to relaunch and read out their new number. Edit the number and press **Join voyage** again. If a hidden invalid number blocks an alternate berth, reselect **Join by ship number**, enter a valid positive integer, then switch back. **Do not clear it and submit.**
3. After a successful join, read the top-left `Hull … / #…` and rank. If you have already joined the wrong live ship, [Leave voyage](run-2RdyMN/16-options.jpg) and keep that tab open. To join as a **new** hand, open the same local Flight URL in another tab, choose Join crew, re-enter the match details and correct ship number. If retaining the same character matters, the tested controls offered no explicit transfer. Do not assume a callsign restores an identity.
4. With duplicate callsigns, **J** cannot distinguish identical officers. **I → Stations** shows **YOU** after taking a free post. Use that and the HUD to confirm your own position. On a crowded hatch, step aside with **D** to see your body separately.

## What happened under contention

Each of the following returned the **same** visible red line: “No open berth • choose another ship or launch your own”. None allocated a guest hand or world. The bridge returned to idle, with editable input and a working Join voyage button. This was a ship-level denial, not a full server, wrong private code or local socket failure.

| Actual state at submission | Evidence | Successful correction in the same match |
|---|---|---|
| No live ship #24; 24 was a design number | [Card](run-2RdyMN/01-design-card.jpg) · [Denial](run-2RdyMN/02-wrong-number.jpg) | Lantern stayed on the same form and changed the number. |
| Non-host #34 had 11 live players when typed; accepting #38's captain filled its 12th place before submit | [Typed](run-2RdyMN/03-last-opening.jpg) · [Full](run-2RdyMN/04-full-rival.jpg) | After Nacre was appointed back to #38, Lantern **manually resubmitted** #34 and boarded as hand 19, Deckhand / Lower deck, with #34 moving. No automatic retry. [HUD](run-2RdyMN/06-last-seat.jpg) |
| Captured #38 was an empty prize, not full | [Prize](run-2RdyMN/05-unassigned-prize.jpg) | Same #38 became joinable under its appointed human captain. [Officer aboard](run-2RdyMN/09-drop-in.jpg) |
| #34 had 11 humans plus one held Relief berth after Lantern left | [Held](run-2RdyMN/08-held-berth.jpg) | Wren changed to #38 in the same tab; the old seat remained protected. No party obtained an extra berth. |
| #36 existed as a split hull, then became an obsolete number on relaunch | [Split](run-2RdyMN/12-split-hull.jpg) · [Retired](run-2RdyMN/13-retired-number.jpg) | Kite retyped the actual replacement **#64** and boarded as officer, same tab. The captain remained Ash, hand 3. [Replacement](run-2RdyMN/14-replacement.jpg) |

**Physical control was correct; visible identification was not.** On the moving prize (#38, design 24), the existing Wren was hand 18, Port 1. The guest was a distinct hand, 21. Both [Crew rows](run-2RdyMN/10-twins.jpg) read `Wren OFFICER 160`; neither had a self marker. Selecting **Starboard 1** moved only 21. [Stations](run-2RdyMN/11-my-station.jpg) showed `Port 1 — WREN` and `Starboard 1 — YOU`, corroborated by the host. On #34, all **11** non-captains spawned together in the lower deck at `(0,0)`. The HUD identified Lantern while the overlapping nameplate said `Crew9 120`. Pressing D moved only hand 19 to about `(3,0)`; the other ten stayed together. [Before](run-2RdyMN/06-last-seat.jpg) · [After](run-2RdyMN/07-step-clear.jpg)

## Seven open acceptance checks and proposed fixes

| Priority | Reproduced issue | Change and acceptance condition |
|---|---|---|
| High | Explicit #38 request restored #1, without a warning or choice. | In Flight's `launch`/`Bridge.StartRun`, distinguish **Resume previous hand** from **Join #38 as a new hand**. The bridge already has `fresh`; use it only for an explicit new multiplayer seat. `GameSession.WelcomePeer` tries a held hand before `p.join`; never silently override an explicit target. On conflict, offer the actual held ship and rank, preserve the ticket on failed attempts and explain the consequence of a fresh seat. Compare the confirmed hull with the request before entering play. Do not move or duplicate a character by callsign. |
| High | [Blank field](run-2RdyMN/25-cleared.jpg) submitted `join:0` and launched [#71 Captain / Helm](run-2RdyMN/26-blank-result.jpg), consuming a hull. | `index.html` / `flight.js`: require a nonempty positive integer when numbered; read `valueAsNumber` and reject invalid values **before** loading. Use a distinct berth kind; only an explicit **Captain a rival ship** may send the launch sentinel. No guest request, new hull or seat for blank input. |
| High | Six distinct refusals shared one generic message. Card selection and the default #1 imply a destination the user may not intend. | Return admission reasons at the `World.Enlist` / `GameSession.WelcomePeer` decision, not a second client-side capacity calculation. Include the requested number and a next action: `#34 full (12/12)`, `#34: 1 place held for reconnect`, `#38 awaits a captain`, `#36 lost — ask for the relaunch number`, or `No current ship #24 — check the HUD #`. Unknown and retired IDs need not be distinguished without a history. Focus/select the field, clear stale errors on edit and label cards “for a new rival ship only.” |
| Medium | `0` correctly failed native validation. Switching to **Join the host’s crew** then hid the invalid field but [Join voyage did nothing](run-2RdyMN/21-hidden-invalid.jpg). Chrome: `An invalid form control with name='' is not focusable.` No start was sent. | In `modeSelect`, disable `joinId` whenever the numbered control is hidden, and make it required only while active. Inactive constraints must not block another berth. |
| Medium | `1.5` and `0` focused the invalid input, but [2147483648](run-2RdyMN/23-overflow.jpg) passed the form and produced `Invalid control message` at the local bridge, before any captain request. [Editing to #64 worked](run-2RdyMN/24-number-fixed.jpg). | Apply `min=1`, `max=2147483647`, `step=1`, finite integral validation, and a field-specific bridge error for malformed numbered input. Keep the user in the form. |
| Medium | Two identical Crew names and ranks with no way to identify oneself. | In `Panels.CrewEntry`, use the same true-hand comparison as `StationItem`. Mark **YOU**, add current post or a short per-hand disambiguator when names collide, and carry it through selection/confirmation. Keep the numeric command key. |
| Medium | Eleven lower-deck bodies shared one spawn point, making another player's nameplate appear over the guest. | `World.Enlist` uses `Add(..., Room.Cabin)` for both new and replaced berths. Choose a clear, walkable lower-deck arrival position off the hatch and existing hands; test both enlist paths with a stationary crew. Keep a local self marker until the player moves. |

## Reproduction and scope

```sh
node Playtest/qa/berth-choice.mjs                        # strict live run; Stage-M exits 2
node Tests/BerthChoice/check.mjs run-2RdyMN             # strict offline replay; exits 2
node Tests/BerthChoice/check.mjs run-2RdyMN --expect-open  # archive verification; exits 0
```

[Runner and limits](../../Tests/BerthChoice/README.md) · [Build log](run-2RdyMN/build.txt). Stage-M's unmodified executable, bundle and DLL; 1366×768 headless Chrome 159.0.8154.113, Lean, sound off. One private match, six clean contexts, seven tabs including the workaround, 15 browser starts, 14 numbered/rival requests reaching the captain, 26 screenshots. No uncaught browser errors or binary traffic; console errors were the reported denials, the invalid hidden control and the oversized integer. In-memory supporting sessions and controlled damage setup, not a WAN, human load, native Unity or microphone test. No production changes. Browser and both child processes closed; `127.0.0.1:39479` and `127.0.0.1:55959` rebound successfully, the disposable saves directory stayed empty, and pinned Stage-M files matched after shutdown.
