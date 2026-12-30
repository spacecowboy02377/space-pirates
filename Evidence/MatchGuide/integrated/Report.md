# Flight-04 private match guide · 128

[Delivered page](../../../Docs/Private-match.html) · [Browser results](proof-zvwEVB/checks.json) · [320 px](proof-zvwEVB/Screen-320.png) · [1440 px](proof-zvwEVB/Screen-1440.png) · [A4](proof-zvwEVB/A4.pdf) · [Letter](proof-zvwEVB/Letter.pdf)

`node Tests/PrivateCard/check.mjs --integrated` passed offline with GPU and WebGL disabled: 14 viewports (320–1920 px), role jumps, keyboard entry and four sibling links. No external requests, browser errors, clipped elements or undersized links. A4 and Letter each produced two portrait pages with backgrounds disabled, all instructions on the intended side, at least 12 pt type. The standalone proof copy and delivered HTML are byte-identical (SHA-256 `ccae2f9967cbffde7bf3c15872c3c01c20870b3022157912e4877e679a71c7da`).

## Cross-check against integrated source

- **Start and privacy:** `Playtest/Host/Program.cs` restricts browser control to loopback. `Session/Direct.cs` and `Network/Wire.cs` use separate direct TCP, numeric addresses, 28777 by default, admission rather than encryption. `Playtest/Host/Bridge.cs` opens the port-save slot only for solo.
- **Berth:** `Playtest/src/index.html`, `flight.js` (`launch`) and `hud.js` (`ownCode`) distinguish the hull card from the captain’s live #. `Session/GameSession.cs` (`WelcomePeer`) checks v4 and guest capacity before reclaim. Without a held hand, host crew uses the host’s current ship, a positive number enlists, and only the explicit rival choice launches a ship.
- **Limits:** `Simulation/Fleet.cs` (`Launch`, `Enlist`) counts the captain in the 3–12 starting crew; eligible AI can be replaced, held places cannot. `Simulation/Prize.cs` (`HasFreeHull`) counts rescue slots against 12 hulls. A host and up to 31 guests share the match, not one ship.
- **Return:** `GameSession.ReturnTickets`, `Disconnect`, `WelcomePeer`, `ConfirmBerth` and `ClientPacket` bind a ticket to the client and endpoint. Acceptance replaces the ticket; refusal does not. A valid hold wins through host tick +2700. The next tick permits fresh enlistment if available, not a transfer. A conflicting numbered request can explain the actual ship in Esc; the guide does not promise a notice for every rejoin. `Tests/BerthRepair/Probe.cs` covers the boundary, concurrent and repeated tickets, relaunch and appointment.
- **Captain:** `Simulation/Watch.cs` (`HandOver`) changes authority without migrating the host. `Session/Instruments.cs` and `Panels.cs` can open Crew automatically on prize selection. Use Crew’s Flag row and confirm the P ID rather than blindly toggling J after Chart. `Simulation/Prize.cs` checks the grantor, prize, rescue exclusion and living loyal subordinate. Appointment preserves that hand; it cannot replace a serving captain.

Source paths beginning Session, Simulation or Network are under `Unity/Assets/Scripts`. Scope: document QA and source review, not a running game, network test, Unity launch or package build. No saves used.
