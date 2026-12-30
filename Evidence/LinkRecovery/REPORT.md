# Flight · local bridge recovery

**14/14 offline Chromium tests passed** ([TAP](check.tap)). [Guest, 1280×720](Join.png) · [Solo, 810×960](Solo.png). Both files passed `node --check`. The existing `Playtest/qa/recovery.mjs` Check-D replay also passed all four cases ([trace](controller.json)); only its output destination was redirected here. Trace hash matched the tested `Playtest/src/flight.js`.

From `D:/space pirates` with the existing Playtest dependencies and local Chromium (`GAME_BROWSER` or Chrome):

```sh
node --test Tests/LinkRecovery/check.mjs
```

- Bridge `error`/`close` is terminal for this page. `#launch` stays disabled. `#commission .manifest` shows `#note`, `#recoveryInfo`, a non-submit `#reloadFlight` button and a PLAY.cmd fallback. Focus starts on the status so held Enter/Space cannot choose reload. A deliberate reload returns to the menu, never sends `start` and does not persist a private code. No new HTML, CSS, protocol or save dependency.
- A private guest may try Join crew if the host is still available; a host starts a new match. Reload retains callsign and settings on the same origin, not the match or a guaranteed berth. Solo distinguishes the last successful save for the selected design, if any, from cargo, contract progress and position.
- The existing leave/reset path clears held controls, trim, pause, tracking and push-to-talk. The dead link is detached before cleanup. Closing the mixer cuts queued voice, late packets are ignored and late mic permission stops its track. Join rejection, remote departure, cancel and voluntary leave keep their live bridge and retry controls. Page exit closes deliberately; a restored cached page offers manual reload.

The suite builds in memory. It exercises the unmodified bundle at the menu under the player CSP with Playwright-routed WebSockets. In-voyage checks use controlled socket events and a no-GPU scene with the real controller, HUD, Foley and a generated browser audio track. Tests observed outgoing 641-byte voice packets before loss, an ended track, zero trim, no extra transmissions or late incoming playback, and no automatic join. No server, installed game, real microphone, player saves, shared build or public network was used. Backend persistence and real peer transport are separate checks.
