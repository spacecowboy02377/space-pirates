# Stage-O startup • offline browser audit

**Strict check: red.** 21 scenarios completed; 8 had findings. 20 reached a rendered Keelwing frame with focus on the flight canvas, including restored-asset retries. With WebGL disabled, both attempts correctly stayed at the menu. No routing or harness failures.

[Results, error stacks, request outcomes and SHA-256](Stage-O/audit.json) · [Runner instructions](../../Tests/StartupCandidate/README.md) · Chrome 159.0.8154.113, 1280×720, 2026-12-29. From the project root:

```sh
node Tests/StartupCandidate/run.mjs --stage=O --strict
```

## Fixes in priority order

Reproduce any row with `--only=<case>` appended. One high-priority exception, five medium-priority recovery issues. No runtime changes made.

| Case | Observed → proposed acceptance check |
|---|---|
| [sky-decode](Stage-O/sky-decode.jpg) · High | Serve only the first ten bytes of Sky.hdr. The menu catches the decode failure, but `flight.js:40:61677` also throws `Cannot read properties of undefined (reading 'image')`. Three’s DataTextureLoader continues after `onError` with no parsed data. Guard the HDR parse path or use a loader that returns on error. Require **zero** page exceptions and keep the working Enter retry. |
| [audio-fetch](Stage-O/audio-fetch.jpg), [audio-offline](Stage-O/audio-offline.jpg), audio-decode | 404, disconnect or truncate wind.wav, then restore it. Set sail sends another stop but makes **no new WAV request**. A disconnect gives a generic launch error rather than naming audio. Reload → Set sail works. `Foley.begin` returns a rejected `ready` promise on the existing context. Reset failed initialization so retry refetches, or offer a reload button. |
| [cancel](Stage-O/cancel.jpg) | With Join waiting, Tab traverses hulls 02 → 05 → 10 → 24 behind the veil before Cancel. After Cancel, focus falls to the document (`BODY`). Make the covered menu inert, focus Cancel on entry and restore Join voyage on exit. |
| [solo-timeout](Stage-O/solo-timeout.jpg) | Withhold the first Solo world. After 18.28s it asks for a host address, crew code and port. Branch the launch timeout on mode: tell Solo players to retry the local deck, not join a match. |
| [delay](Stage-O/delay.jpg) | Hold the local socket handshake for 19.12s. Launch correctly stays disabled and Enter sends nothing, but “Connecting…” has no recovery action. Add a bounded connection hint or manual reload while preserving late-open recovery. |
| [refused](Stage-O/refused.jpg) | Send the bridge status `Cannot connect: ConnectionRefused`. It is displayed verbatim. Suggest checking the host and TCP port. The second, code-related denial already gives guidance. Both return focus to Join voyage; Enter retries without a page reload. |

## Confirmed recovery

- [Unavailable before open](Stage-O/unavailable.jpg) and [closed during join](Stage-O/disconnect.jpg): status takes focus, Enter/Space do not auto-reload, Tab → Reload flight deck → Enter opens a fresh mock socket. The private code is clear. [Join timeout](Stage-O/timeout.jpg) returns at 18.04s. Late worlds after refusal, timeout or Cancel did not enter flight.
- [Missing script](Stage-O/bootstrap.jpg): disabled launch, no socket until reload. [WebGL disabled](Stage-O/webgl.jpg): graphics acceleration/browser guidance and no start. No required asset failure sent start before restoration.
- [Earth](Stage-O/texture-fetch.jpg), [hull](Stage-O/model-fetch.jpg), [deck](Stage-O/fittings-decode.jpg) and sky: all 8 fetch/decode failures recovered via Enter. Four failed optional LODs did not prevent launch. All measured notes fit at the tested size.

**Boundary:** `Evidence/Builds/Stage-O/Flight`, `flight.js` SHA-256 `9eed0dcb9955b29d12a6249dfb625151c8fdd9a43c1b1149fce3ab300e5e9bd4`. All 70 inputs rechecked. No application patch or rebuild. Offline Playwright intercepted HTTP and WebSocket at a synthetic loopback URL; no listener, native host, save or microphone. Refusals are injected bridge statuses, not real TCP attempts. Success uses the recorded FleetPerf world. This verifies client recovery, not native multiplayer or prolonged play.
