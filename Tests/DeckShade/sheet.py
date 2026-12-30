"""Make a labelled side-by-side from captured PNGs only; no game or browser."""
from pathlib import Path
import json
import sys
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[2] / 'Evidence' / 'DeckShade'
label = sys.argv[1] if len(sys.argv) > 1 else 'review'
assert label.replace('-', '').replace('_', '').isalnum()
folder = root / label
views = json.loads((folder / 'result.json').read_text())['views']
font = ImageFont.load_default(size=16)
small = ImageFont.load_default(size=14)
board = Image.new('RGB', (1248, 1176), '#0b1420')
ink = ImageDraw.Draw(board)
cols = [(24, 'Stock', 'before'), (430, 'Candidate', 'after'), (836, 'Luma removed  /  16x', 'delta')]
ink.text((24, 14), 'FLIGHT   /   DECK SHADE      1280 x 720    HIGH', font=font, fill='#76e9e2')
for x, title, _ in cols:
    ink.text((x, 43), title, font=font, fill='#f2dba3')
for row, (key, desc) in enumerate([('boards', 'Timber'), ('cabin', 'Cabin grille'), ('port', 'Port'), ('deck', 'Weather deck'), ('battle', 'Battle')]):
    v = views[key]
    y = 78 + row * 218
    if key == 'battle':
        text = f"{v['all']['changed']:,} changed pixels   /   full view, reduced"
    else:
        stat = v['stats']['tight']
        text = f"Deck within 6 cm of the soles: {stat['before']:.2f} to {stat['after']:.2f}   /   3x crop"
    ink.text((24, y), desc, font=font, fill='#f0f5f7')
    ink.text((194, y+2), text, font=small, fill='#a7b9ca')
    for x, _, suffix in cols:
        with Image.open(folder / f'{key}-{suffix}.png') as img:
            if key == 'battle':
                sample = img.resize((320, 180), Image.Resampling.LANCZOS)
                x += 32
            else:
                cx, cy = v['anchor']
                sample = img.crop((cx-64, cy-36, cx+64, cy+24)).resize((384, 180), Image.Resampling.NEAREST)
            board.paste(sample, (x, y+24))
board.save(folder / 'comparison.png')
