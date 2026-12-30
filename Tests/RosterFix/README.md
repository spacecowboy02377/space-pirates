# 114 — keep a drawn row bound to its target

From `D:/space pirates`, for parent review (not applied to shared files):

```bash
git apply --check Evidence/RosterFix/roster.patch Evidence/RosterFix/selectors.patch
python -B Tests/RosterFix/run.py --patch
```

- `roster.patch` is the production change: only `Session/Instruments.cs` and `Session/Panels.cs`. It uses the displayed lock in `course:<lock>[:stop]`, outbound `board:<lock>` and `command:<escort>:<lock>`. `Select()` can replace a lost lock, so `Press()` compares the original key against the current action before sending an order. A new key also prevents reuse of the old Flight button. Bare helm shortcuts, return/withdraw, callsigns, promotion and release are unchanged. No world, save, network, HUD or PanelKeys edits.
- `selectors.patch` is separate, QA only. In particular `Tests/PanelKeys/run.mjs` must look up the *outbound* key after picking ore rather than reusing Recall. Neither patch replaces `Evidence/PanelKeys/panel-keys.patch`.
- `run.py` uses a disposable source copy under `Evidence/RosterFix`, installed SDK 8 references and existing local Chrome/Node dependencies. Without `--patch` it tests current source as is (use this after integration); `--quick` runs just the browser/host probe. The full gate runs unmodified ReadablePilot plain mode, PanelKeys checks, and offline Flight input. The harness uses real buttons, guest panel presses, the order codec and an in-process host. No sockets, renderers, microphone, Unity or user saves. Screenshots, order traces and source hashes are under `candidate/` or `source/`. The earlier Stage-Q binary reproduction is under `Evidence/ReadablePilot/114/Stage-Q/`; do not confuse its PDB with current source.
- `compat.py` is supplementary selector coverage. `--baseline` reproduces the two legacy suite failures without either patch: Convoy waits for surrender without fighting, Nameplates lacks `Placards.cs` in its compiler list. `--fixtures` separately checks Convoy using the private `fixtures.patch` sidearm loop plus the current NativeLayout CPU recorder and font-risk scan. This third patch is **not** part of the roster change. Geometry checks are not Unity player measurements. See `Evidence/RosterFix/{selectors,compat-source,compat-fixtures}` for the individual logs.
