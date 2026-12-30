# Stage-J • Flight browser startup

**From D:/space pirates:** `node Tests/StartupAudit/audit.mjs` • 15 scenarios × original and [isolated UI proposal](../../Tests/StartupAudit/startup-ui.diff). Chrome 159.0.8154.113, offline Playwright; intercepted HTTP and WebSocket only. [Screenshot comparison](before-after.png) · [Raw routes, errors, draws and hashes](audit.json)

**Recovery:** No failed launch sent a start command. Once visual assets were restored, [Set sail worked](screens/texture-decode-recovered.png). Audio needed a [page reload](screens/audio-decode-recovered.png): clicking again made **no second WAV request**. A missing script left Set sail enabled. The proposal disables it until connected and changes the messages, not the loaders. Corrupt HDR still caused a secondary uncaught “Cannot read properties of undefined (reading 'image')” in both versions; retry worked.

**Optional hulls:** [All available](screens/control.png) → [05 missing, 10 truncated, 24 aborted](screens/far-mixed.png) → [all four missing](screens/far-none.png). No warning on screen. The affected ships drew full models; healthy far models stayed in use. Lean view, local FleetPerf frame filtered to a flagship plus four distant ships. Verified unique GLB index counts and passing WebGL depth samples in the main framebuffer, not just the HUD.

Each message links to the 1280×720 screenshot. Proposed notes also fit at 1024×576 and 1920×1080. “Corrupt” is HTTP 200 with a truncated GLB or invalid bytes. The displayed origin is a reserved test fixture. No server, player, saves or build; the patch was projected onto Stage-J responses in memory only.

| Fault | Stage-J | Proposal | Verified recovery |
|---|---|---|---|
| WebGL 2 · disabled | [`Launch failed: Error creating WebGL context.`](screens/webgl.png) | [`WebGL 2 failed. Enable graphics acceleration or try another browser.`](screens/proposal-webgl.png) | Blocked while disabled |
| flight.js · 404 | [`Preparing navigation…`](screens/bootstrap.png) | [`Starting… If stuck, reload or re-extract the full game.`](screens/proposal-bootstrap.png) | Reload → Set sail |
| surface/Earth.png · abort | [`Launch failed: undefined`](screens/texture-fetch.png) | [`Could not load Earth.png. Restore the files and retry.`](screens/proposal-texture-fetch.png) | Set sail |
| surface/Earth.png · corrupt | [`Launch failed: undefined`](screens/texture-decode.png) | [`Could not load Earth.png. Restore the files and retry.`](screens/proposal-texture-decode.png) | Set sail |
| hull/02.glb · 404 | [`Launch failed: fetch for "http://startup.invalid/hull/02.glb" responded with 404: Not Found`](screens/model-fetch.png) | [`Could not load 02.glb. Restore the files and retry.`](screens/proposal-model-fetch.png) | Set sail |
| hull/02.glb · corrupt | [`Launch failed: Invalid DataView length 12`](screens/model-decode.png) | [`Launch failed. Reload (F5) or re-extract the full game.`](screens/proposal-model-decode.png) | Set sail |
| hull/deck.json · abort | [`Launch failed: Failed to fetch`](screens/fittings-fetch.png) | [`Launch failed. Reload (F5) or re-extract the full game.`](screens/proposal-fittings-fetch.png) | Set sail |
| hull/deck.json · corrupt | [`Launch failed: Unexpected token 'b', "broken asset" is not valid JSON`](screens/fittings-decode.png) | [`Launch failed. Reload (F5) or re-extract the full game.`](screens/proposal-fittings-decode.png) | Set sail |
| surface/Sky.hdr · 404 | [`Launch failed: fetch for "http://startup.invalid/surface/Sky.hdr" responded with 404: Not Found`](screens/sky-fetch.png) | [`Could not load Sky.hdr. Restore the files and retry.`](screens/proposal-sky-fetch.png) | Set sail |
| surface/Sky.hdr · corrupt | [`Launch failed: THREE.RGBELoader: Read Error: no header found`](screens/sky-decode.png) | [`Launch failed. Reload (F5) or re-extract the full game.`](screens/proposal-sky-decode.png) | Set sail |
| fx/wind.wav · 404 | [`Launch failed: Missing Foley: wind`](screens/audio-fetch.png) | [`Audio failed. Restore the game files, then reload (F5).`](screens/proposal-audio-fetch.png) | Reload → Set sail |
| fx/wind.wav · corrupt | [`Launch failed: Unable to decode audio data`](screens/audio-decode.png) | [`Audio failed. Restore the game files, then reload (F5).`](screens/proposal-audio-decode.png) | Reload → Set sail |
