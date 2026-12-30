# Solar Cutthroats · Flight 04.5

**To play here, double-click `PLAY-04-5.cmd` in this folder.** This opens the tested Windows x64 build, not the older development player. Leave its console running. If a tab doesn't appear, open the printed `127.0.0.1` address in Edge or Chrome with graphics acceleration enabled. No Unity installation or account is needed to play this version.

- **Try a boarding run:** choose **02 Keelwing → Solo → Raid → Set sail**. Press **K**, select **Ion drive**, close with **K**, fire **Space**. When the rival is disabled press **Enter**. Close to under 64 m, press **B**, and fight the captain immediately with **F** when ready or **Space** within 4.8 m. Don't keep blasting the hull if you want to capture it. Review terms, choose the outcome, then appoint someone to command the prize.
- **Learn without raiders:** select **Free sail**. Press **N** then **Enter** to approach ore. Let the pilot stop. **M** mines. When the hold fills, **P** heads home. **O** docks within 99 m, sells the haul and banks your loadout. **G** goes ashore. Use **F1** for the guide or **Esc** for settings.
- **Bring friends:** each player needs the same Flight 04.5 build. Use a trusted LAN or private VPN, not a public port. See [Private match](Docs/Private-match.html). **V** is push-to-talk; a nearby rival can hear you. Solo equipment does not carry into private matches.
- **Run a match without tying it to a captain:** open `HOST-04-5.cmd` once. The default `127.0.0.1` is for this PC only. For friends use this PC’s private LAN/VPN IPv4, TCP 28777, **R** for Raid or **F** for Free sail, and a fresh, throwaway code. Keep the console open. The connection is not encrypted. Never forward the port to the internet. Press **Enter** in that console to end the match.
- **Sign on:** everyone, including the operator if playing, opens `PLAY-04-5.cmd` separately, chooses **Join crew**, and enters the shared match details. Pick **Captain a rival ship** to launch a new ship with 3–12 hands including yourself (4+ recommended). Hired hands fill the other seats. Friends choose **Join by ship number** and enter the **#** on the captain’s HUD, not the design number. [See the controls](Evidence/Release045/Harbour.png).
- **Find yourself during boarding:** the small cyan chevron marks your head or feet. Gold corners pick out your opponent. When you fight on deck the stern gallery opens up so it doesn’t hide either of you. [What changed](Evidence/Gallery/Watch.png).
- **Patch a leak:** check **H**. Red cabin lights mean there’s a breach to tend. Hold position through the 3-second deployment. Blue means a robot is working and you can leave. Air keeps escaping until the seal is complete, and exterior damage may still need an EVA. [04.4 cabin during repair](Evidence/Release044/Keelwing.png).
- **Call a broadside:** at the helm, choose a rival and a section. Use **F** when it says **Order volley**. Human gunners use **K → Match #…**, close **K**, then fire with **Space**. Hired gunners can fire on the order. [See it in three steps](Evidence/Release042/Broadside.jpg).
- **If the target changes:** check its **#**. Releasing a held fire button or a held **K** firing row won’t shoot at the replacement. Click again, or refocus the row and press **Space**. In the flight view **Space** fires immediately. [Two ships, one name](Evidence/Release043/Two-Ships.png).

**Have an older save?** Use its matching launcher: `PLAY-04-4.cmd` for [04.4](Evidence/Release044/RESULTS.md), `PLAY-04-3.cmd` for [04.3](Evidence/Release043/RESULTS.md), `PLAY-04-2.cmd` for [04.2](Evidence/Release042/RESULTS.md), `PLAY-04-1.cmd` for [04.1](Evidence/Release041/RESULTS.md), `PLAY-04.cmd` for [04](Evidence/Release04/RESULTS.md). Each has its own save folder. No saves were moved. Use `PLAY-04-5.cmd` for the new build, not the development `PLAY.cmd` at this root.

## Files

| What you want | Where it lives |
|---|---|
| Play or check the files | `Builds/Milestones/Flight-04-5/PLAY.cmd` or `CHECK.cmd` |
| Clean Windows copy for your other PC | `Builds/Milestones/Flight-04-5.zip` — extract first, then run `PLAY.cmd` |
| Player guides | [Handbook](Docs/Handbook.html) · [Interactive first voyage](Docs/First-voyage.html) · [Controls](Docs/Field-guide.md) |
| Sail into Earth’s shadow | [Eclipse comparison](Evidence/Umbra/TransitB/Eclipse.mp4) · [Deck lights](Evidence/Binnacle/Rails.png) · [Stern view](Evidence/Gallery/Watch.png) |
| Watch a real battle | [04.2 solo raid · 27 s](Evidence/LastSalvo/take-10-enbi0t0a/Last-Salvo.mp4) · [Sail tear and breakup](Evidence/LastSalvo/take-10-enbi0t0a/Damage.png) · [What happened](Evidence/LastSalvo/README.md) |
| Turn, isolate or break up a fitted ship · download near/far GLBs | [Fitted Fleet](Art/FittedFleet/Fleet.html) · [Four-ship plate](Art/FittedFleet/Plates/Fleet.jpg) · [Verification](Evidence/FittedFleet/RESULTS.md) |
| Edit the fitted ships in Blender | [Studio guide](Art/FittedFleet/Studio-guide.md) · `Art/FittedFleet/Studios.zip` · [Rebuild from Workshop](Tools/FittedFleet/README.md) |
| Compare approved concepts with the earlier base meshes | [Offline Drydock](Art/Drydock/Drydock.html) · `Art/Drydock/Drydock-source.zip` |
| Native Unity project | `Unity/` in this workspace or `Builds/Milestones/Unity-04-5-source.zip` for a frozen source snapshot |
| Rebuild both clients · editable Blender ships | [Developer instructions](DEVELOP.md) · `Builds/Milestones/Solar-Cutthroats-04-5-developer.zip` |
| Checked playthroughs, performance and limitations | [Flight 04.5 verification](Evidence/Release045/RESULTS.md) · [40 captures](Evidence/Release045/Contact.jpg) · [Refit checks](Evidence/Fairlead/README.md) |
| Rules shared by both clients | `Unity/Assets/Scripts/Simulation/` and `Unity/Assets/Scripts/Session/` |
| Flight renderer and local player | `Playtest/src/` and `Playtest/Host/` |
| Build tools, tests, evidence and prior versions | `Tools/`, `Tests/`, `Evidence/`, `Builds/Milestones/` · [Architecture](Docs/Architecture.md) |

**Save before leaving.** Dock to bank each hull's equipment, credits and accepted contract. This is not a mid-battle checkpoint. Raid and Free sail share that hull's slot. This copy uses `Builds/Milestones/Flight-04-5/Builds/Playtest/Saves/` after first banking. To migrate, close both copies, back up both save folders, and transfer the desired `.json` and `.json.bak` pairs together. Don't distribute your played folder; use the clean ZIP.

**Unity status:** Flight runs the real C# game rules with a separate Three.js/WebGL renderer. It is not a capture of the Unity renderer. The native Windows build previously stopped at Unity licensing. Sign in privately in Unity Hub and activate an eligible license under Settings → Licenses. Use **2022.3.57f1** with Windows x64 Mono support, import the `Unity/` project and let HDRP **14.0.11** finish, then close the Editor. [Native build and smoke instructions](Tools/UnityReady/README.md) are in this workspace. The source ZIP is not a native executable.
