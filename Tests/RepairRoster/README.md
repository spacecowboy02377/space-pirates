# H / Repairs — private presentation candidate

[Patch](../../Evidence/RepairRoster/roster.patch) · [Narrow-screen comparison](../../Evidence/RepairRoster/compare.png) · [Before](../../Evidence/RepairRoster/baseline/probe.log) · [After](../../Evidence/RepairRoster/candidate/probe.log) · [Browser audit](../../Evidence/RepairRoster/candidate/browser.json)

**Reproduction.** Two guests named Morgan routed to equal displayed losses in reverse hand order. At frame 6 the captain saw `Crew en route` twice; at frame 66 both said `Placing 3s`. Neither showed which player was responsible. The replacement watch also looked like an unnamed player. A nearby E approach can share a socket with a routed player until the first arrival; looking up just the first walker missed another real hand.

**Candidate, not applied to source.** The only edits are tab 4 in `Session/Panels.cs` and changing the existing `Triage.WalkTicks` helper to `internal` so the roster can use the same travel estimator. No new model fields, rules, client branches, HUD dimensions or action handlers. `Callsigns.Pirate(hand,0)` identifies human P2/P3 and relief B3. `~2s` counts down to the socket, not the seal. `Hold` (you) / `Placing` (another hand) uses the placement deadline. `Weaving` / `Robot` uses that socket's independent timer and drops the hand. Long R captions use `To` instead of `Route`; long curtain placements use Fore/Aft, retaining the loss and ordinal. Free target names, row order, keys and tones are preserved.

The comparison is eight unscaled crops of real Flight screenshots at 800×500. Top: baseline, walking, guest placing, relief. Bottom: returning hand with robot, two robots, two curtain approaches, two curtain placements. Full screenshots are under `Evidence/RepairRoster/candidate/`.

## Reproduce from the game root

Uses existing .NET 8 Roslyn, Python with Pillow and Windows UI fonts, `patch`, Node, installed Playtest dependencies, Chrome and the local `Builds/Milestones/Flight-04-3` asset bundle. No restore, install, listener, account, Unity Editor, player save or remote asset fetch. Runs use separate temporary trees inside `Evidence/RepairRoster/`.

```sh
# Before integration: expected exit 1 on the original source. Keep this control.
python -B Tests/RepairRoster/run.py --label baseline
# Private patch only. The two audits must have identical input revisions.
python -B Tests/RepairRoster/run.py --patch
node Tests/RepairRoster/render.mjs candidate --compare
```

After integration, verify the actual files without reapplying the patch or replacing the control:

```sh
python -B Tests/RepairRoster/run.py
node Tests/RepairRoster/render.mjs actual
```

## Verification and limits

- `Probe.cs` exchanges real `GameSession` packets in memory. It exercises the two Morgans, countdown to arrival, disconnect, stale explicit route rejection, relief, resume, handoff, separate robot clocks, exterior route, overlapping E approach, interruption and 12 occupied seats across designs 2, 5, 10 and 24. The original failed 38 roster assertions. The candidate passed plus the existing RepairRoute, Triage and Session/DeckChecks. Early failing examples are in `Evidence/RepairRoster/iterations/`.
- All 25 paired frames match on world state, non-row UI, action keys and tones. `Managed.cs` paints the unchanged Unity `CanvasHud` against NativeLayout's recording surface at 800×500, 1024×768 and 1280×720: 154 paints and 600 row-centre checks, no estimated font overflow. This is managed layout and hit testing, **not native Unity rendering**.
- `render.mjs` replays the packets into the actual offline WebGL2 Flight client with intercepted local resources and a replay socket. It verified 48 candidate and 2 control panel presentations at 800×500 and 1280×720, all four hull assets, DOM text and bounds, keyboard and pointer actions, focused accessible name, and releasing Space after a selected repair disappears. The 16 screenshots and their hashes are recorded in `candidate/browser.json`. At 800×500 the two long curtain assignments fit together at the end of the list, both walking and placing.
- Supplementary isolated offline controller tests: [PanelKeys](../../Evidence/RepairRoster/PanelKeys.log) 12/12 and [FlightFocus](../../Evidence/RepairRoster/FlightFocus.log) 22/22. These use manual frames, not the WebGL rendering evidence above.
