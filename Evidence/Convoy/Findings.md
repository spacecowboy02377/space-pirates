# 93 · Cooperative mining escort

**Reachable, not a shared contract.** Four scripted non-bot seats in two allied human-captained hulls finished the rotation, refitted, signed Iron run and departed together. No permanent lock reproduced. These are shared .NET commands and snapshots, not volunteer observations or a frontend/network test. See [controls and runner](../../Tests/Convoy/README.md), [full trace](all.log), [strict prompt repro](strict.log) and [repeat check](recheck.log). Frame labels are 30 Hz host time at observation; clients receive every third frame.

### Who gets paid

Each starts with 250 cr. Before mining, Ash accepted the NPC Silk Knife. Its 55 cargo plus 105 first capture stayed with Keelwing. Birch's completed **personal** prize job followed the appointment to the emptied Silk Knife and paid on docking. Dune joined after the capture. No human ship was plundered. The table separates setup from the two mutually exclusive mining voyages. Amounts are per person in credits; each expression is sale share + contract.

| Human | Commission | Rotate duties: two cuts | Keep duties: same cuts | Later recovery, keep-duties branch only |
|---|---:|---:|---:|---:|
| Ash, Keelwing captain | 80 + 175 | 193 + 175 = 368 | 250 + 175 = 425 | 0 |
| Cedar, Keelwing officer | 80 + 175 | 193 + 175 = 368 | 249 + 175 = 424 | 0 |
| Birch, Silk Knife captain | 0 + 175 | 119 + 175 = 294 | 63 + 0 = 63 | 157 + 175 = 332 |
| Dune, Silk Knife officer | 0 | 119 + 175 = 294 | 62 + 0 = 62 | 157 + 175 = 332 |

- At Gold #6, Cedar cut 314 cr over 50 s. Birch's ship salvaged 53 from Shearwater during extraction. At Gold #3, Dune cut 185 over 20 s while Ash's ship salvaged 72 from Secondhand Ghost. The holds were 386 and 238; docking paid 624 in shares plus 700 in jobs = **1,324 cr**. One cutter advanced both signed humans on its own hull. No early cash, allied claim sharing, visible handoff in J/U alongside, hired-hand payment or repeat payment on empty re-dock. Host and guest wallets agreed. The two captains bought plating (110) and coils (165); both officers bought suits (85 each). At f5430 both crews were heading to fresh iron #2.
- Without swapping, Keelwing held 499 gold. Silk Knife spent six intercepts and eight battery rounds and banked just 125 salvage. No escort fee or Gold progress. The two cuts on one ship still earned **one** 175 bonus per signer, not two. Total **974 cr**, 350 less. The generic Anchorage message was +249/+62 by ship; Voyage log and wallets correctly gave Ash and Birch the one-credit remainders. The guards could not take a new job at f5778. Mining #30 together on the return trip resolved their jobs and reopened the factor without resets. The accompanying ship earned zero that trip.

### Protection and controls

- In paired #3 controls both ships were present, escort guns silent. The same Ghost missile (same observation frame f4488, position, velocity and target) hit Silk Knife at f4538 without intervention. One L from Cedar at f4491, 24 m away, deflected it at f4530; the miner had no field. At cut completion miner hull was **74.40 without, 94.24 with one field, 100 with active defence**. The first two runs left identical holds. The active defence eliminated the raider and reduced observed incoming shots from five to one. These are specific encounters, not win rates. Friendly lookout fire, B and joining the other hull's live claim with M were denied.
- **Misleading navigation advice.** U says “Close to 54 m • Enter to set course” even with no course button for Birch under orders or Cedar off helm (f1272). For Dune (f3594), Enter says “Flagship course • desert in Crew to break away”; this officer has no Desert row. Enter did not override the route. Waiting for arrival or having the flagship release the helm preserves the alliance. `--strict` exits 1 on these prompts, not a failed voyage. See `Session/Panels.cs` Trade, `Simulation/Exchange.cs` MiningBlock and `Session/Explain.cs` Denied.
- Combat lockout was local. At f5070 both ships were within 99 m; Ash still had 6.8 s and O was refused, but Birch docked and paid only Silk Knife. Ash docked after the timer. `Simulation/Exchange.cs` Extract/Dock and `Simulation/Prize.cs` Reward explain the payment boundaries.
