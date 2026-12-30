# Open-world availability audit — task 26

**A Raid can run out of rivals for the rest of the voyage.** Capturing, rather than destroying, all opponents makes this possible. The factor will then offer a contract the remaining crew cannot finish or exchange without outside help. Gold and iron do replenish. The separate 12-hull limit can prevent the very player arrivals that would restore opposition.

This is a command-driven reproduction of availability risks, not a patch or a claim that the documented hull/crew caps are incorrect. [Run instructions](../../Tests/OpenWorld/README.md) · [Results](results.txt) · [Frame-accurate commands](orders.tsv) · [Independent replay](replay.txt) · [Compiled rules](sources.sha256).

## 1. Successful captures end solo opposition and can lock the contract slot

- **`raid`** — fresh Raid, Keelwing 02, crew 6, no saved state. The captain captured all three AI ships by frame 3,759 (125.3 s), without another player or any state edits. At the factor, **Take a prize** was selectable and accepted at frame 4,768. No chart rival appeared in the next 108,000 ticks. T cycled to iron instead. Back at the factor the contract remained at zero progress, and both **Iron run** and **Gold run** were refused: “Visit the factor with no active contract.”
- **`fleet`** — same captures, but the captain appointed a hired hand on each prize and released each helm. Three sailing AI ships, all allied, still zero rivals for another full hour. Counting AI ships would miss this failure.
- **`ore`** — a player officer joined and helped board; the crew accepted survivors, lost and relaunched its flagship, then absorbed four newly launched human crews. With six player identities and six hulls, the captain and officer completed 252 alternating deliveries. There were **zero chart rivals in all 448,130 ticks of active trading** (4 h 8 min 57.7 s). Signing the prize contract after that still blocked both replacement jobs.
- **`free`** — the smallest contract-only reproduction. Fresh Free sail intentionally has no rivals; the factor nevertheless accepted the prize contract after 48 frames of walking. No progress or switch after 15 minutes and a fresh visit.

**Why the solo case is not just a long wait:** `Session/GameSession.cs:35–40` calls `Simulation/Watch.cs:8–22` once. Its guarded `Populate` creates three opponents only in Raid. `Watch.cs:57–61` replaces *lost, crewed AI* ships; it does not restock a faction. `Simulation/Prize.cs:158–188` moves or removes the crew and turns the captured hull into an allied, non-AI prize. Appointment retains the alliance, and releasing orders is not desertion (`Prize.cs:51–65`; `Watch.cs:140–147`). With no opponent, no new human or departing ally, and no pending rescues, the rules have no autonomous source of new enemies. This is a same-voyage conclusion, not a claim about restarts or every multiplayer arrangement.

`Session/Panels.cs:146` lists all three jobs. `Simulation/Exchange.cs:61,85` requires an empty slot to sign and positive progress to clear a contract at dock. `Prize.cs:127–135` credits the first boarded defeat of an eligible opposing hull. There is no public abandon action. An empty chart does **not** prevent ordinary mining or trading; it blocks the pending prize job and use of that slot for other jobs.

## 2. Hull capacity can strand new captains

**`cap`** — after the AI sweep, a human rival launched, was split and relaunched twice, then surrendered repeatedly. Seven bounty/rescue cycles grew the map from five to twelve hulls; the next rescue recycled its hull at the limit. Accepting the last crew left one flagship and eleven uncrewed prizes. After the other player disconnected, a new independent launch failed both after 95 seconds and after another two hours with no rivals. One player was online. Joining the flagship as crew still worked until its twelve berths were occupied. At that point launch, host enlistment and direct enlistment on **every** prize failed with only eleven remote connections.

**Recovery was conditional, not automatic.** Appointing a human to one prize opened a berth on the flagship. Releasing that helm and having the appointee desert restored an opponent. Taking that already-claimed hull gave zero prize progress; taking its fresh rescue replacement gave one, and docking cleared the job. A solo player cannot issue a hired captain's desertion command.

**`ai12`** — a separate route to launch denial: the host docked and eight independent captains joined and departed, leaving eight caretakers plus the three initial AI. An hour later there were no active berth reservations, but no launch slot either. Host enlistment still worked. The six-hull control allowed both. `Prize.cs:104–109` counts occupied hull slots; `Simulation/Fleet.cs:63–78,83–94` rejects AI/prize enlistment and removes only empty expired wrecks. `Watch.cs:38–45,57–61` converts departed lone captains to AI and recommissions their ships; ticket expiry does not free a hull. This respects the hard limit but makes launch capacity depend on departed players and idle prizes.

## 3. Positive controls

- In hour-long `ai6` and `ai12` runs (join design/crew seeds **2606**, **2612**), 303 of 306 AI losses had already recommissioned; three wrecks were still pending at cutoff. At one-second samples after initial grace, minimum hostile counts passing `World.Enemy` were 2 and 4 respectively, **not** necessarily within weapon range. Minimum unowned, ready gold/iron deposits were 6/13 and 4/11.
- In `gold`, eleven captains simultaneously depleted all eleven gold deposits; 21 iron deposits remained free. A twelfth captain joined and signed during the shortage. All gold returned after 2,701 ticks (~90.03 s); that captain mined deposit #33 and banked 185 + 175 = **360 credits**. `Exchange.cs:89–104` clears ownership and sets the recharge clock.
- The six-player `ore` crew earned **77,994 credits** across 126 iron and 126 gold contracts. Each docking checked the combined wallets and contract reset; a cargo shortage did not explain the missing enemies.

## Verification and follow-up

Eight fresh worlds, **1,180,232 ticks** (10 h 55 min 41 s combined), 3,161 player orders, 58 join requests. The audit reports 12 failed availability checks out of 23, not twelve distinct defects. A second pass drove the recorded orders through `GameSession`, matched every recorded disposition and reproduced all eight final public-world SHA-256 values. No sockets, saves, shared build outputs or real player accounts were involved.

Potential acceptance criteria for a future fix: after a documented grace period replenish independent Raid opponents when capacity allows, never replace an owned prize silently, and exclude allied escorts from the opposition count. Make a permanently blocked job cancellable or replaceable without payout (including Free sail). Provide a deliberate way to retire idle prizes and a reservation-safe policy for abandoned hulls; preserve human crew, valid reservations and the hard cap. No shared rules were changed here.
