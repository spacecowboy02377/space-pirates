"""Contact sheets of verified GL and HUD frames. All measurements are from the original PNGs."""
import json
import sys
from hashlib import sha256
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[2] / 'Evidence' / 'FinishFix'
run = (root / sys.argv[1]).resolve()
assert run.parent == root
raw = json.loads((run / 'result.json').read_text())
compare = json.loads((run / 'comparison.json').read_text())
title = ImageFont.truetype('segoeuib.ttf', 29)
label = ImageFont.truetype('segoeuib.ttf', 19)
small = ImageFont.truetype('consola.ttf', 16)
width, height, margin, gap = 544, 306, 24, 14


def sheet(filename, heading, rows, crops=None):
    page = Image.new('RGB', (width * 2 + margin * 2 + gap, 125 + len(rows) * (height + 52)), '#071424')
    d = ImageDraw.Draw(page)
    d.text((margin, 12), heading, '#faf2e2', title)
    note = '2x nearest-neighbour crops  /  identical framing  /  differences below refer to the full frame' if crops else 'Flight source  /  matched packets and camera  /  SwiftShader WebGL 2  /  no timing comparison'
    d.text((margin, 54), note, '#b9cbd8', small)
    for index, text in enumerate(('BEFORE    /    separate uploads', 'AFTER    /    shared uploads')):
        d.text((margin + index * (width + gap), 84), text, ('#f7c87d', '#6dedcf')[index], label)
    for i, (name, caption) in enumerate(rows):
        top = 117 + i * (height + 52)
        for j, key in enumerate(('before', 'after')):
            path = run / key / (name + '.png')
            meta = raw['cases'][key]['frames'][name.removesuffix('-hud')]
            assert sha256(path.read_bytes()).hexdigest() == meta['hud' if name.endswith('-hud') else 'png']
            frame = Image.open(path).convert('RGB')
            if crops:
                x, y = crops[name]
                frame = frame.crop((x, y, x + width // 2, y + height // 2))
            frame = frame.resize((width, height), Image.Resampling.NEAREST if crops else Image.Resampling.LANCZOS)
            page.paste(frame, (margin + j * (width + gap), top))
        y = top + height + 5
        d.text((margin, y), caption, '#f1f6fa', label)
        diff = compare['images'][name + '.png']
        text = 'identical pixels' if not diff['differentPixels'] else f"{diff['differentPixels']} pixels differ   max: {diff['peak']} / 255   p99: {diff['p99']}"
        d.text((page.width - margin, y + 3), text, '#97e2d8', small, anchor='ra')
    page.save(run / filename)


sheet('fittings.png', '01   /   Repair, cabin and deck finishes', [
    ('tick-30-starboard', 'Packed tick 30 · hole 117 · visible side'),
    ('chart-hud', 'Cabin · Tab opens Chart'),
    ('working-hud', 'Cabin · H / R · hull robot sealing the leak'),
    ('returned', 'Cabin · live repair after returning below'),
    ('deck', 'Top deck · exposed repair socket'),
    ('outer-skin', 'After seal · exterior damage state retained')])
sheet('fleet.png', '02   /   Distant paint, hit cutout and interception', [
    ('tick-29', 'Lean · four full and eight distant rigs'),
    ('tick-30', 'First repair · seven robot meshes submitted behind hull'),
    ('intact', 'High · Shearwater before fore-sail hit'),
    ('cutout', 'Fore-sail cutout · dark hull retained'),
    ('flare', 'Lookout flare · viewed from helm')])
sheet('skins.png', '03   /   Four full-detail hulls', [
    ('skin-02', '02   Keelwing'), ('skin-05', '05   Silk Knife'),
    ('skin-10', '10   Shearwater'), ('skin-24', '24   Secondhand Ghost')])
sheet('details.png', '04   /   Surface details', [
    ('tick-30-starboard', 'Repair 117 · robot between the lower sails'),
    ('inside', 'Repair 35 · below deck, panel closed'),
    ('deck', 'Repair 35 · upper deck'),
    ('cutout', 'Shearwater · fore-sail tear')],
    {'tick-30-starboard': (345, 318), 'inside': (365, 235), 'deck': (422, 257), 'cutout': (434, 105)})
