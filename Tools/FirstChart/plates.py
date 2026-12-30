"""Pixel coordinates refer to the reviewed Flight Test PNGs, not the displayed size.
The same rectangles locate the guides on the overview and supply the enlarged readings.
"""
from typing import NamedTuple


class Reading(NamedTuple):
    box: tuple[int, int, int, int]
    side: str
    label: str
    note: str


class Plate(NamedTuple):
    source: str
    sha256: str
    a: Reading
    b: Reading


BRIDGE = 'BridgeDeck/release/'
PLUNDER = 'Plunder/2026-12-29T09-51-05-903Z-KjqhJb/'
PLATES = {
    'choose': Plate('QA/Launch-2-1600.png', '8435dbbc2569d739db671da3aba1192d00a4882b00ad3e82c53662daf2dbed4e',
        Reading((76, 362, 251, 422), 'east', 'Solo', 'Start here, not Host match or Join crew.'),
        Reading((324, 514, 577, 596), 'east', 'Free sail', 'Choose “No raiders” on the right. Raid is still selected in this shot.')),
    'contract': Plate(BRIDGE+'03-Factor.png', '3b8401b72a941b3f7eff4f32ec9795b58472f8b396d3a0293d9572f32129e502',
        Reading((848, 635, 1097, 706), 'west', 'Factor', 'Look for gold scales on the floor, right of the armourer.'),
        Reading((997, 496, 1349, 542), 'north', 'Iron run', 'The first job in Trade pays an extra 175 cr on delivery.')),
    'course': Plate(BRIDGE+'04-Contract.png', 'bca9415bf167c7bcebeb36af5a309b61f466df05f98dc283fef614f42de32a90',
        Reading((996, 460, 1350, 507), 'west', 'Deposit', 'Iron · 2 is the target. 10 s is cutting time, not travel time.'),
        Reading((996, 309, 1350, 357), 'north', 'Sail to Iron', 'This row names your destination. Selecting a rock alone won’t move you.')),
    'mine': Plate(BRIDGE+'05-Cutting.png', 'a26678125dfbf9dd7902c06d9cd80a14d53ba35a8dd9d8ebf9aeaf132b86e27c',
        Reading((617, 17, 918, 100), 'west', 'Speed', 'Read the last number: 0.0 m/s here. The tether is 54 m.'),
        Reading((616, 629, 919, 676), 'east', 'Cutter', '25% is only a quarter of the seam. Wait for the hold to increase.')),
    'bank': Plate(BRIDGE+'07-Receipt.png', '68896ae3c24b88239f55970275e1025ca853790a99c65433a31904157742d6f9',
        Reading((1165, 18, 1517, 115), 'west', 'Port range', '97 m from Anchorage. Check the port name, not just the range.'),
        Reading((997, 444, 1291, 480), 'west', 'Receipt', 'Your share and the contract bonus appear separately in the log.')),
    'disable': Plate(BRIDGE+'08-Gunnery.png', 'f864b0eee7576e3cccef3d68caad06469281d1948750261689b5e284da25ce91',
        Reading((998, 556, 1198, 590), 'west', 'Focus', 'Scroll down past Hull to Ion drive, or cycle sections with Z.'),
        Reading((435, 739, 693, 793), 'west', 'Storm lance', 'Fire from the helm. The volley beside it can destroy the prize.')),
    'board': Plate(PLUNDER+'05-disabled-captain.png', '9ea878a12502b4a41c731726b7ef2a3c4a7cd2fe77414350cb4c421427efa6c2',
        Reading((725, 7, 952, 78), 'west', 'Disabled', '56 m and 100% hull. Taking out the drive is enough.'),
        Reading((338, 402, 622, 434), 'west', 'Board', 'The B prompt appears above the weapon controls.')),
    'duel': Plate('QA/Prize-Boarding.png', '4703afbcbf40424a34585a66c4548532ec98ada2279cdccb95a4bfa649c7f025',
        Reading((620, 624, 732, 690), 'west', 'Target', 'The gold diamond marks Briar. Check the rank in Crew.'),
        Reading((714, 770, 936, 828), 'east', 'Sidearm', 'On deck, F fires your pistol instead of directing the ship’s guns.')),
    'terms': Plate('QA/Prize-Terms.png', '39f204a3c16b28624444031842f45ebad89c20d4bb2685ec9a46854ee93bba8e',
        Reading((670, 60, 930, 104), 'west', 'Terms clock', 'Enemy surrendered starts a new 30 s clock, separate from suit air.'),
        Reading((1039, 316, 1403, 366), 'west', 'Accept their crew', 'Take full loot and the survivors, not the bounty.')),
    'prize': Plate('QA/Prize-Prize.png', '75b5c05831e4677dd42007ac13f700e3d69c9a70b5dbe930c5779b49c2934f70',
        Reading((1041, 447, 1402, 499), 'west', 'Nominee', 'Vale is the selected officer here. Your crew may have different names.'),
        Reading((1041, 325, 1402, 378), 'north', 'Promote', 'Check the name on “Give prize” before assigning the ship.')),
}
