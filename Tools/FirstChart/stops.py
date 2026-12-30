"""Captain's script. Square brackets denote keys, asterisks denote labels on screen."""
from dataclasses import dataclass


@dataclass(frozen=True)
class Stop:
    slug: str
    label: str
    title: str
    scene: str
    first: str
    second: str
    check: str
    question: str
    answer: str


STOPS = (
    Stop('choose', 'Voyage', 'Choose Free sail',
         'The launch menu with turquoise Keelwing selected. Raid is lit; Free sail is beside it.',
         'Pick *02 Keelwing* and *Solo*. Keep four hands. Hired hands fill the empty stations.',
         'Switch from Raid to *Free sail* for a quiet run. Choose *Set sail* to start near Anchorage.',
         'Look for *Captain / Helm* under your ship’s name. In Solo, [Esc] pauses the game while you read.',
         'Where are the in-game hints?',
         '[F1] opens the Guide. Keep *First Watch* on for solo hints. Free sail loads this hull’s last port save, if any.'),
    Stop('contract', 'Factor', 'Sign the iron run',
         'Anchorage market. The gold scales mark the factor to the right of the pink armourer.',
         'At the starting helm, [O] docks. Press [G] for the market. Walk forward with [W], then right with [D] to the *Factor*.',
         'In *Trade*, choose *Iron run*. If the panel is shut, press [E] at the stall. Press [O] to cast off.',
         'Watch for *Contract signed*, then *Clear of Anchorage*.',
         'No Iron run on offer?',
         'Check [U] Trade. Already signed for iron? Cast off. For gold, mine gold instead. With *Take a prize* and no fresh rival, the factor offers *Swap to Iron run* without paying out the old job. You can sell ore even without a contract.'),
    Stop('course', 'Course', 'Plot a course',
         'Keelwing at the helm. The Chart shows an iron deposit 137 metres away with a ten-second cut.',
         'At the helm [1], press [N] for the nearest available deposit. If it’s gold, open [Tab] Chart and select *Iron* under Deposits.',
         'Press [Enter] once to sail to the selected rock. Let the pilot turn and brake. Steering or pressing [Enter] again cancels the course.',
         'The distance in the upper right should fall.',
         'Claimed or recharging?',
         '[N] skips unavailable deposits, but not gold. Check the new target before plotting. A short cut, such as *10 s*, gets you home sooner.'),
    Stop('mine', 'Mine', 'Cut the seam',
         'A beam runs from Keelwing to the ore at 40 metres. The ship is stopped and the cutter reads 25%.',
         'Wait until the rock is within *54 m* and speed is *8 m/s or less*. If you’re still drifting, [C] brakes.',
         'Press [M] once. Stay still while *Extract iron* fills. A second [M] or leaving the tether cancels the cut.',
         'Wait for *Iron secured* and a larger *hold* before you move.',
         'The beam stopped early?',
         'Stay inside 54 m and below 9 m/s for the full 10–60 s cut. A recharge timer and a larger hold mean it finished. Otherwise check [U] Trade, brake and start again.'),
    Stop('bank', 'Bank', 'Bank the haul',
         'Keelwing serviced 97 metres from Anchorage. The voyage log records the sale and the contract payment.',
         'Press [P] to sail home. At the helm, within *99 m* of Anchorage and clear of combat, press [O] to dock. The port sells the cargo automatically.',
         'Check [F1] → *Voyage log*. Here, 84 cr for iron plus 175 cr for the contract paid 259 cr. Your figures may differ.',
         '*Anchorage • serviced*, an empty hold and higher credits. Solo banks by hull design, not mid-flight.',
         'Port closed?',
         'Wait out the combat lock (32 s after the last hostile action). Return your boarding party, repel intruders and restore your ship. Take the helm with [1] and try [O] again.'),
    Stop('disable', 'Disable', 'Aim for the drive',
         'Gunnery aboard Secondhand Ghost. The Focus list is still on Hull. Storm lance is ready at the helm.',
         'After banking, [Esc] → *Leave voyage*. Choose *Solo → Raid → Set sail*. At the helm, [T] cycles rivals. In [K] Gunnery, scroll down and select *Ion drive* under *Focus*.',
         'Press [K] to close. With a clear shot inside *200 m*, tap [Space] once for the storm lance. Don’t order a volley.',
         'Wait for *Disabled* under the rival’s name. Keep the hull intact.',
         'Still under sail?',
         'Check [Z] reads *Ion drive*. If [F] says *Hold fire*, press it to stop the guns. Close with [Enter] if needed, wait out their screen and let the lance recharge before trying again.'),
    Stop('board', 'Board', 'Close and board',
         'Shearwater beside a disabled Silk Knife at 56 metres. The helm strip offers Board.',
         'Keep the *Disabled* ship selected. If outside boarding range, press [Enter] to close unless the pilot is already on course.',
         'When the range drops *below 64 m*, press [B] before they repair the drive. Your own ship must still be able to sail.',
         'Your station changes from *Helm* to *Boarding*.',
         'No boarding prompt?',
         'The display rounds distance. Aim for about 60 m. If they’ve regained power, disable the drive again. Refill your suit before crossing; [B] aboard the rival sends you back.'),
    Stop('duel', 'Duel', 'Find their captain',
         'On the enemy deck. Briar has a gold target mark, and the command strip now shows Cutlass and Sidearm.',
         'Check [J] Crew → *Hostiles* and select their *Captain*. Match decks: [2] below, [3] above. Use [WASD] to close.',
         'On the same deck, tap [F] for your sidearm within *35 m* or [Space] for the cutlass within *4.8 m*. Strike again when ready.',
         'When the captain falls or they surrender, stop at *Review terms*.',
         'Running out of air?',
         'The basic suit lasts 30 s outside. [2] takes you below to refill. Watch the EVA tank before going back up. [B] withdraws to your own ship.'),
    Stop('terms', 'Terms', 'Take the surrender',
         'The defenders have yielded. In Crew, the offer to accept their crew is above Claim bounty and Withdraw.',
         'At *Enemy surrendered*, press [Space] to review terms. Decide within *30 s*. Stay in boarding range with a living boarder aboard.',
         'Click *Accept their crew* for full loot and surviving hands. The ship becomes a prize. Don’t press [B] here: it withdraws you.',
         'Look for *Prize secured*. You’re back at your own helm.',
         'Too few berths?',
         'If the combined crew needs more than 12 berths, withdraw or choose *Claim bounty* instead of accepting survivors. Withdrawing the last boarder lets terms lapse.'),
    Stop('prize', 'Promote', 'Give them the helm',
         'The prize is selected. Crew shows an eligible officer and the Promote Vale / Give prize command.',
         'In *Crew* ([J] if closed), pick a living, loyal subordinate under *Eligible for command*. If needed, select the prize first on the [Tab] Chart.',
         'Choose *Promote* with their name near the top of Crew. Your original ship stays the flagship.',
         'The escort now reads *Under sail*. Use [P] then [O] to bank the loot once the port is clear.',
         'How do I call them back?',
         'Select the escort, then use [J] → *Recall*. To send it elsewhere, select a destination on the Chart and choose *Order* in Crew. Appoint promptly: at capacity an idle prize can be retired after 90 s.'),
)
