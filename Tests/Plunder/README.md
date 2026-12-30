# Plunder — private Flight acceptance

From `D:/space pirates` in Git Bash with the project's existing Playwright Core and Chrome:

```sh
node Playtest/qa/plunder.mjs
# Or point at a different packaged local Flight executable and unused UI port:
node Playtest/qa/plunder.mjs --exe 'Builds/Milestones/Flight-03/Builds/Playtest/SolarCutthroats.exe' --port 39421
# Offline replay of the checks on the captured Flight-03 match:
node Tests/Plunder/receipt.mjs Evidence/Plunder/2026-12-29T08-45-28-641Z-B3Dr6w
```

`--exe` accepts project-relative or absolute paths inside this project. Keep `Flight/` beside the executable. `GAME_BROWSER` can point at an installed Chromium. This test starts its **own** host, never attaches to an existing server, refuses player UI ports, uses a fresh private TCP port and code, and cleans up its own child. No remote destinations, microphone permission, V input, or audible output. The game's built-in private-match listener is a LAN listener, distinct from the loopback-only HTTP deck; both join addresses are `127.0.0.1`. Use a trusted test machine. No services, firewall changes or port forwarding are needed.

Each run makes `Evidence/Plunder/<UTC>-<unique suffix>/` with a new `saves/`, `match.json` and unmodified PNGs. A failure returns nonzero and includes visible fault HUDs where available. The manifest records player actions, HUD text, screen filenames, timing in ms relative to launch, wallet deltas, errors and host exit. The code is not saved. Readings precede screenshots by a rendering interval; moving values can differ slightly. Browser pages are separate sessions, not human volunteers. Standard hired AI fills unclaimed seats; Free sail excludes roaming raiders. Private credits are in-match only.

## Reproduce with public controls

1. In three separate Lean, sound-off clients, host Free sail as **Cobalt** (05 Silk Knife), join as **Flint** (10 Shearwater, Captain a rival ship), then join by **Flint's displayed ship number** as **Wren** (officer). Use the same new private port and code. Check **J** for the manifest.
2. Both captains **N** to the same iron seam, then **Enter** together. Each presses **M** as the pilot brakes inside 54 m below 6 m/s (a margin under 8 m/s). The faster, closer Silk Knife starts extracting. Shearwater's claim is rejected. No early hit or voluntary transfer.
3. Both raiders **T** lock Silk Knife. Flint **K → Ion drive → K**, reverses with **S** to about 51 m and brakes with **C**. Wren **5**, **F** to mark. Wait for **Iron secured**, 84 in the miner's hold and 0 in the other hold.
4. Flint **Space** to disable; if needed **Enter** to close. Both raiders **B** inside 64 m. Both raiders and the defending captain use **F** sidearms while available. With the defending captain down, Flint **Space → Claim bounty**. No surrender button. **J** closes the prize assignment panel; nobody moves onto the prize.
5. Flint **P** home, **O** inside 99 m during lockout. After Neutral port, Wren tries **O** before Flint uses **O**. Check both pirate wallets, the empty hold and the rescued skipper. Flint **O**, **O** to cast off and re-dock without a second payday. Host **Esc → End hosted match**.

The receipt is intentionally pinned to Flight-03 rules: one 84-credit shipment plus 105 first-capture credit and 45 bounty, divided between two player seats. The HUD reports the resulting 234, not an itemised breakdown. The verifier checks positive and negative outcomes, not just a green docking message. A later balance or wording change should trigger review, not silent rebaselining. This route does not test accepting survivors, award persistence, an assigned prize captain, or distant peers.
