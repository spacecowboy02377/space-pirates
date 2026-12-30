# 96 · Flight panel keyboard access

[Apply this unified diff](panel-keys.patch) from project root. It reproduced the tested four files with zero fuzz, including the updated readiness HUD. No shared source or build was edited.

[Stock](voyage-eXNsL9/audit.json) sent `tab:1` instead of entering Stations. Shift+Tab now enters visible actions; Tab/Shift+Tab and ↑↓ wrap through Close. Enter/Space activate once. ← returns to flight. Page keys and Home/End scroll. Focus follows the command, never its replacement; disappearance parks focus on the panel.

- [32 Chromium checks](chromium.tap): 10 new plus 22 FlightFocus. Accessibility tree, visible focus, 800×500 through 2560×1080, Escape, F2, lift, aim, recovery and held keys. [25 timing traces](fixture.json) matched stock byte-for-byte.
- [Free sail](voyage-RqIkEn/audit.json): all seven shortcuts plus Voyage log. Held Enter bought [one suit](voyage-RqIkEn/suit.jpg), 250→165 cr. Space [signed Iron run](voyage-RqIkEn/signed.jpg).
- [Raid](raid-yB42yG/audit.json): accept, appoint, release, order, [recall](raid-yB42yG/recall.jpg); escort 209→124 m, flagship stationary.

Private .NET host, Stage-P assets, localhost:39492 released. Rerun after integration: `node --test Tests/PanelKeys/check.mjs`.
