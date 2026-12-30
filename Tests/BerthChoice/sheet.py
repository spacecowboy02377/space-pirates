"""Optional contact sheet of the archived run; labels are outside unmodified screenshot crops."""
import hashlib
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[2] / 'Evidence' / 'BerthChoice'
run = root / 'run-2RdyMN'
shots = json.loads((run / 'report.json').read_text(encoding='utf8'))['shots']
canvas = Image.new('RGB', (1494, 1168), '#0a1420')
draw = ImageDraw.Draw(canvas)
fonts = Path('C:/Windows/Fonts')


def text(x, y, words, size=21, color='#dfedf3', bold=False):
    face = ImageFont.truetype(str(fonts / ('seguisb.ttf' if bold else 'segoeui.ttf')), size)
    draw.text((x, y), words, fill=color, font=face)


def panel(col, top, label, area, title, caption):
    x = 34 + col * 484
    path = run / shots[label]['file']
    assert hashlib.sha256(path.read_bytes()).hexdigest() == shots[label]['sha256']
    crop = Image.open(path).crop(area)
    assert crop.width <= 452 and crop.height <= 226
    text(x, top, title, 21, '#7de4dd', True)
    y = top + 42
    draw.rectangle((x, y, x+451, y+225), fill='#101f2d', outline='#29475c')
    canvas.paste(crop, (x+(452-crop.width)//2, y+(226-crop.height)//2))
    text(x, y+238, caption, 18)


text(34, 24, 'SOLAR CUTTHROATS     /     FLIGHT    •    STAGE-M     /     69', 17, '#edca93', True)
text(32, 52, 'The guest asked for #38. The same tab sent them back to #1.', 39, '#f2f2eb', True)
text(34, 113, 'One live match. These are crops from the guest’s screen; hand IDs in the captions come from the captain’s roster.', 21)
menu = (57, 408, 498, 632)
hud = (10, 10, 338, 200)
panel(0, 170, 'correction', menu, '01    Explicit correction', 'After Leave voyage, Drift typed 38.')
panel(1, 170, 'correction-result', hud, '02    Same tab: wrong ship', 'The host received 38 but restored hand 25 on #1.')
panel(2, 170, 'new-tab', hud, '03    New tab: right ship, new hand', 'Drift reached #38 as deckhand 27, not officer 25.')
panel(0, 498, 'full-rival', menu, '04    Full non-host ship', 'Six different refusals showed this same line.')
panel(1, 498, 'cleared', menu, '05    Number erased', 'The selected berth still says Join by ship number.')
panel(2, 498, 'blank-result', hud, '06    Unrequested rival ship', 'Blank became 0. The guest took the helm of #71.')
panel(0, 826, 'twins', (880, 326, 1207, 481), '07    Two officers named Wren', 'Crew does not distinguish the two players.')
panel(1, 826, 'my-station', (880, 364, 1207, 506), '08    Stations identifies the guest', 'Hand 21 moved. Hand 18 stayed at Port 1.')
panel(2, 826, 'step-clear', (363, 280, 810, 504), '09    Stepping clear of the hatch', 'Lantern moved right. Ten hands stayed stacked.')
canvas.save(root / 'Overview.png')
print(root / 'Overview.png')
