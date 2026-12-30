"""Inspect actual WebGL framebuffers against matched FX-off renders."""
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/Salvos'
OBJ = ROOT / 'Tests/Salvos/obj'
DATA = json.loads((OUT / 'webgl.json').read_bytes())


def pixels(path):
    return np.asarray(Image.open(path).convert('RGB'), dtype=np.int16)


checks = 0
for name, view in DATA['stills'].items():
    frame = pixels(OUT / f'{name}.png')
    off = pixels(OBJ / f'{name}-off.png')
    mask = np.abs(frame - off).max(axis=2) > 40
    assert view['extraCalls'] == 1 and view['extraTris'] > 0
    assert mask.sum() > 3000, (name, 'no visible salvo')
    heads = []
    found = 0
    for role in ('muzzles', 'heads'):
        for x, y, z in view[role]:
            x, y = round(x), round(y)
            if x < 16 or y < 16 or x >= 1584 or y >= 884 or not -1 < z < 1:
                continue
            crop = np.s_[y-16:y+16, x-16:x+16]
            lit = frame[crop][mask[crop]]
            assert len(lit) > 24, (name, role, x, y, len(lit))
            if role == 'heads':
                heads.append(lit.mean(axis=0))
            found += 1
    if name in ('24-broadside', '24-lean'):
        assert len(heads) == 5 and found == 10
        chroma = np.ptp(heads, axis=1)
        assert chroma.min() >= 24, (name, 'white-out', chroma)
    print(f'{name}: {mask.sum()} changed pixels, {found} projected muzzle/bolt windows lit')
    checks += found

assert checks >= 48
for k, shot in enumerate(DATA['rounds']):
    frame = pixels(OBJ / f'round-{k}.png')
    on = frame.max(axis=2) > 75
    y, x = np.where(on)
    u, v, _ = shot['head']
    assert np.any((x-u)**2 + (y-v)**2 < 3**2), 'head misses measured projection'
    assert x.min() > 12 and x.max() < 1188 and y.min() > 12 and y.max() < 208
    assert u - x.min() > 250 and x.max() - u < 60, 'not a finite trailing stroke'
    assert on[:, round(u)-8:round(u)+8].sum() > 2*on[:, round(u)-250:round(u)-234].sum()
    r, g, b = frame[on].mean(axis=0)
    assert (r > g + 40 and g > b + 30, r > g + 70 and g < 85,
            r > g and g > b + 20 and g > 115, b > g > r + 55, b > r > g + 55)[k], (k, r, g, b)
    print(f'Kind {k}: {len(x)} lit pixels, mean {r:.0f}/{g:.0f}/{b:.0f}, {x.max()-x.min()} px, taper OK')
print(f'{checks} observed muzzle/head windows, both HDR and Lean, 5 distinct finite packets OK')

# The same camera on four wire packets. Compare the actual moving head with
# the same scene rendered without Salvos; do not draw a path or reticle here.
hit = next(v for v in DATA['hits'] if v['kind'] == 1)
views = DATA['crossing']
assert len(views) == 4 and len(DATA['hits']) == 5
assert all(v['hullAfter'] < v['hullBefore'] and v['speed'] > 10 for v in DATA['hits'])
assert views[0]['target'][1] - views[-1]['target'][1] > 60
assert views[-2]['frame'] < hit['impact']['frame'] <= views[-1]['frame']
sheet = Image.new('RGB', (1600, 110+len(views)*530), '#08111e')
label = ImageDraw.Draw(sheet)


def font(size, bold=False):
    try:
        return ImageFont.truetype('seguisb.ttf' if bold else 'segoeui.ttf', size)
    except OSError:
        return ImageFont.load_default(size=size)


label.text((36, 16), 'Missile intercept', '#fff3d7', font(36, True))
label.text((36, 65), f"Target at launch: {hit['speed']:.2f} m/s    /    Travel before hit: {hit['travel']:.2f} m    /    "
           f"Impact: tick {hit['impact']['frame']}    /    Hull: {hit['hullBefore']} to {hit['hullAfter']}", '#b7cbda', font(23))
label.text((1562, 30), 'FLIGHT   /   WEBGL     •     10 Hz SNAPSHOTS', '#77dbda', font(21, True), anchor='ra')
prev = 0
for i, view in enumerate(views):
    name = f"crossing-{view['frame']}"
    frame = pixels(OBJ / f'{name}.png')
    off = pixels(OBJ / f'{name}-off.png')
    mask = np.abs(frame-off).max(axis=2) > 40
    if i < 3:
        x, y, z = view['head']
        assert view['extraCalls'] == 1 and view['extraTris'] > 0
        assert x > prev+300 and -1 < z < 1 and mask.sum() > 100
        assert mask[round(y)-4:round(y)+5, round(x)-4:round(x)+5].sum() > 10, (name, 'missing head')
        prev = x
    else:
        assert view['head'] is None and not mask.any() and view['extraCalls'] == view['extraTris'] == 0
    top = 110+530*i
    label.text((36, top+7), f"TICK {view['frame']}     +{(view['frame']-hit['launch'])/30:.2f} s", '#77dbda', font(21, True))
    label.text((1560, top+7), 'In flight' if i < 3 else f"{hit['impact']['text']}   /   0 projectile draws",
               '#fff3d7', font(21, True), anchor='ra')
    sheet.paste(Image.fromarray(frame[52:538].astype('uint8')), (0, top+44))
    print(f"{name}: {mask.sum()} changed pixels and {view['extraCalls']} extra draw(s)")
sheet.save(OUT / 'moving-intercept.png')
