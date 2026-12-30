"""Bake the offline damage-control sheet from local Flight Test captures only."""
from base64 import b64encode
from io import BytesIO
import json
from pathlib import Path
import re

from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EVIDENCE = ROOT / 'Evidence'
FRAMES = Path('RescueCard/Frames-094140')
FX = EVIDENCE / 'BreachFX'
DEST = ROOT / 'Docs' / 'Damage-control.html'
MARK = '<!-- Built by Tools/RescueCard from local Flight Test frames. -->'

# Keep the two jet scales identical. Print the stitch detail larger than life.
CROPS = {
    'jet': ('BreachFX/hull-24-flight.png', (202, 120, 1226, 584), 860),
    'weak': ('BreachFX/low-pressure-flight.png', (202, 120, 1226, 584), 860),
    'scar': ('BreachFX/scar-flight.png', (222, 158, 1118, 564), 810),
    'deploy': ('BreachFX/deploy-flight.png', (287, 77, 987, 657), 460),
    'weave': ('BreachFX/weave-flight.png', (284, 77, 984, 657), 460),
    'cabin': ('Fitout/Gundeck.png', (370, 380, 1550, 840), 720),
    'deck': ('Fitout/Repair.png', (400, 404, 1580, 864), 720),
    'keel': (FRAMES / '6-view.png', None, 590),
    'seal': ('BreachFX/inside-flight.png', (328, 163, 808, 595), 384),
    'full': ('BreachFX/refilled-flight.png', (328, 163, 808, 595), 384),
    'baseline': ('BridgeDeck/release/02-Guide.png', (26, 122, 356, 194), 330),
    'deadline': (FRAMES / '1-advice.png', None, 220),
    'holds': (FRAMES / '2-advice.png', None, 220),
    'tank': (FRAMES / '6-status.png', None, 202),
}

# Each view, gauge and state strip is cropped from a single evidence frame.
SEQUENCE = [
    ('One unattended hull leak', 76, 99, 97, '1 air leak · R to repair',
     'Captain on the lower grating between gun rows.'),
    ('Cabin: left site', 76, 95, 91, 'Nanites · hands free / 2%',
     'Back at the helm, looking across the purple sails.'),
    ('Residual outer skin', 76, 83, 69, 'Hull sealed · outer skin exposed',
     'Repairs: Reserve 82% · pressure rising · Patch Hull skin −24 · 3 EVA OK.'),
    ('Plating: deployment', 76, 83, 100, 'Deploying tool / 2%',
     'On the top deck the captain places a second tool beside the rail.'),
    ('Plating: autonomous completion', 100, 83, 100, 'No damage reported',
     'Back at the lower-deck hatch as the hull repair completes.'),
]


def guard_case():
    run = json.loads((EVIDENCE / FRAMES / 'index.json').read_text(encoding='utf-8'))
    points = {row['label']: row for row in run['checkpoints']}
    for label, hull, air, pressure, *_ in SEQUENCE:
        row = points[label]
        assert row['ship'] == 'Secondhand Ghost'
        assert (row['hull'], row['air'], row['kPa']) == (hull, air, pressure), label
    assert points['Cabin: autonomous completion']['kPa'] == 68
    samples = json.loads((FX / 'render.json').read_text(encoding='utf-8'))['samples']
    pressures = {row['name']: round(row['pressure']) for row in samples}
    assert (pressures['hull-24'], pressures['low-pressure']) == (99, 43)
    # The plate is not a tank gauge. Check both close-ups still show the claimed bars.
    assert [round(8 * pressures[key] / 100) for key in ('inside', 'refilled')] == [2, 8]


def image(source, box, max_width, alt, *, lossless=False):
    with Image.open(EVIDENCE / source) as frame:
        box = box or (0, 0, frame.width, frame.height)
        x0, y0, x1, y1 = box
        assert 0 <= x0 < x1 <= frame.width and 0 <= y0 < y1 <= frame.height, source
        view = frame.crop(box).convert('RGB')
    view.thumbnail((max_width, view.height), Image.Resampling.LANCZOS)
    output = BytesIO()
    if lossless:
        view.save(output, format='PNG', optimize=True)
        mime = 'png'
    else:
        view.save(output, format='JPEG', quality=91, optimize=True, subsampling=0)
        mime = 'jpeg'
    data = b64encode(output.getvalue()).decode('ascii')
    return f'<img alt="{alt}" width="{view.width}" height="{view.height}" src="data:image/{mime};base64,{data}">'


def frame(number):
    _, hull, air, pressure, activity, scene = SEQUENCE[number - 1]
    readout = f'Structure {hull}%, air {air}%, pressure {pressure} kPa.'
    return ('<div class="pair">' + image(FRAMES / f'{number}-view.png', None, 520, scene, lossless=number == 3)
            + '<div class="hud">' + image(FRAMES / f'{number}-gauge.png', None, 240, readout, lossless=True)
            + image(FRAMES / f'{number}-status.png', None, 240, activity, lossless=True) + '</div></div>')


def insert(match):
    kind, name, alt = match.groups()
    if kind == 'frame':
        return frame(int(name))
    if kind == 'symbol':
        svg = (ROOT / 'Playtest/src/mark.svg').read_text(encoding='utf-8').strip()
        svg = svg.replace('xmlns="http://www.w3.org/2000/svg"', 'aria-hidden="true" focusable="false"')
        return svg.replace('#efc88f', 'currentColor')
    return image(*CROPS[name], alt, lossless=name in {'baseline', 'tank', 'deadline', 'holds'})


def build():
    guard_case()
    if DEST.exists() and MARK not in DEST.read_text(encoding='utf-8')[:240]:
        raise FileExistsError('Unrecognised document; refusing to overwrite it.')
    template = (HERE / 'sheet.html.in').read_text(encoding='utf-8')
    html = re.sub(r'\{\{(frame|image|symbol):(\w+)(?:\|([^}]+))?\}\}', insert, template)
    assert MARK in html[:240] and '{{' not in html and html.count('<img ') == len(CROPS) + 3 * len(SEQUENCE)
    assert not re.search(r'https?:|file:|@import|@font-face|<script\b|url\s*\(', html, re.I)
    DEST.write_text(html, encoding='utf-8', newline='\n')
    print(f'{DEST.name}: {DEST.stat().st_size:,} bytes; {html.count("<img ")} embedded crops; five matched frames')


if __name__ == '__main__':
    build()
