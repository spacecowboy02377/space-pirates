# Offline startup check

From `D:/space pirates` (Node 20+, installed `Playtest/node_modules/playwright-core`, local Chrome or `GAME_BROWSER`):

```sh
node Tests/StartupCandidate/run.mjs --stage=O --strict
node Tests/StartupCandidate/run.mjs --stage=Evidence/Builds/Stage-O/Flight --only=delay,refused,webgl
```

Pass a stage label, `Stage-<label>` or its directory under `Evidence/Builds`, with or without `Flight`. No source build, browser download, bridge or port binding. A full run replaces that stage’s `Evidence/StartupCandidate/Stage-<label>/audit.json` and compact screenshots. `--only` is console-only; use the case IDs from `results[].id`. Run serially. The handshake and first-world tests use real elapsed time.

The browser runs offline with service workers blocked; Playwright fulfills HTTP directly from the stage and terminates the WebSocket in-process. `flight.js`, `index.html` and `style.css` are never edited. The bootstrap test returns a 404 instead of the script, then restores it. Other faults are missing, aborted or truncated asset responses. Successful starts use the first recorded packed FleetPerf world, changing only `online` and `host` for join. This checks the bundled client, not native network behavior.

Check `stable`, `files` (SHA-256), `hits` (targeted requests), `ops` (no payloads), `messages`, `frame`, `exceptions`, `issues` and any `failure`. A verified path means its sequence completed, not necessarily that it was bug-free. Failed assertions, routing errors or uncaught page exceptions exit nonzero. `--strict` also fails on UX findings; expected console errors from deliberate faults are recorded separately. See [Stage-O findings](../../Evidence/StartupCandidate/report.md).
