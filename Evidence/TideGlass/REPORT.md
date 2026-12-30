# TideGlass — Flight HUD layout

**Layout passed; the staged runtime still reports launch and focus issues.** CSS and static HTML only in the client. All 78 original IDs and 24 `data-*` hooks retained. The sky and scope still fill the viewport. The Chart now scrolls in the space between the top instruments and the command/repair rows. Loss removes the tray and action controls while keeping the ship and suit readouts. Loading teaches helm-specific W/S, A/D and C plus F1 and Esc.

## Evidence

One muted, audio-input-disabled Chrome 159.0.8154.113 at a time, Lean, solo, Secondhand Ghost. Copied `Evidence/Builds/Stage-H` to private scratch, replaced only its HTML/CSS, started only the private copy on loopback port 0 with fresh saves in the run folder. No asset build, shared session, player save, host/join submission, mic or Unity. Temporary stages and processes removed. These are CSS-pixel readings from the actual browser, not an accessibility certification.

| Viewport | Air & tank | Readiness | Alarm | Progress | Close hit area | Tray → repair gap |
|---|---:|---:|---:|---:|---:|---:|
| 800×520 | 11 | 11 | 12 | 12 | 27×27 | 6 |
| 1280×720 | 12.17 | 11 | 12.53 | 12 | 33×33 | 7 |
| 2560×1080 | 14 | 15.2 | 17.4 | 15.2 | 48×48 | 11 |

- [Before](check-NJlTh0/checks.json): 193 repeated layout flags, including 6.68 px air, 6.87 px readiness, 7.16 px close glyph and missing 800px pointer Options. [Before Chart](check-NJlTh0/chart-800.png) / [after](check-bhZvTg/chart-800.png).
- [Full ViewAccess pass — raw frames](full-O73omg/layout.json) / [layout checks](full-O73omg/checks.json): 13 states × 3 sizes, 1,020 button checks (226 after scrolling), no layout or browser errors. The 800px [repair screen](full-O73omg/repair-chart-800.png) puts the bottom of Chart at y344 and the top of progress at y350. The existing alarm correctly says **sealing**. Natural loss with Chart open exposed only Relaunch at all three sizes; relaunch succeeded.
- [Wide boarding](full-O73omg/boarding-2560.png) radar caption measured **16.04:1** against an adjacent background sample on bright Earth, versus 1.15:1 in ViewAccess. [Gun](full-O73omg/gun-1280.png) 16.96:1, repair 16.94:1. No estimate below 4.5 across the three shots (57 samples).
- [Extended sweep](check-bhZvTg/layout.json) / [checks](check-bhZvTg/checks.json): 13 viewport shapes from 800×520 to 2560×1080. 39 menu layouts plus 70 HUD views, 2,087 button checks, no layout or browser errors. Includes all six stations and seven panels, long callsign, keyboard aim trim and pointer Options. [Launch help](check-bhZvTg/launch-800.png) · [Options](check-bhZvTg/options-800.png) · [Guide](check-bhZvTg/tab-7-800.png) · [Gunnery](check-bhZvTg/gunnery-800.png).

## Runtime handoff

The standalone Stage-H JS still emits the initial dock or volley message in `Playtest/src/flight.js` (`readout.message(hand.rank…` after `readout.reset()`). It contradicted the new station on 12 full-pass frames and 39 rapid-resize sweep frames. **Remove only that introductory message call**, retaining sound/scene startup. The live keycaps, advice and static loading help are sufficient. CSS cannot select a toast by its text; hiding the whole toast would also discard real notices. The old Stage-H bundle also let focus escape behind Options on all three sizes; verify the other owner's JS in the integrated stage. No runtime JS was changed by this pass. The [runner](../../Tests/TideGlass/README.md) records these as external issues and returns exit 2 when they are the only findings.
