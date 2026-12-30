"""Measure the private Flight renderer, not an artist's approximation."""
from io import BytesIO
import json
from pathlib import Path
import subprocess

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Evidence/CanvasWind'
render = json.loads((OUT / 'render.json').read_bytes())
fleet = json.loads((ROOT / 'Art/Anchors/fleet.json').read_bytes())
assert not render['errors'] and len(render['shots']) == 32
assert len(render['uploads']) == 4
summary = []
small = ImageFont.load_default(size=16)
title = ImageFont.load_default(size=22)
board = Image.new('RGB', (1650, 1140), '#0a111d')
text = ImageDraw.Draw(board)
text.text((16, 12), 'SOLAR CURTAINS   /   FLIGHT   /   WebGL 2', font=title, fill='#f0f2fc')
for j, label in enumerate(['01   Profile', '02   Gust', '03   Lance tear', '04   Motion after tear    /    difference ×6']):
    text.text((16 + j * 408, 53), label, font=small, fill='#99b6ca')


def delta(a, b):
    return np.abs(a - b).max(axis=2)


def changed(a, b):
    return int((delta(a, b) > 8).sum())


for row, (code, design) in enumerate(fleet.items()):
    shots = {r['name']: r for r in render['shots'] if r['code'] == code}
    assert len(shots) == 8 and not any(s['error'] for s in shots.values())
    assert len({(s['calls'], s['triangles']) for s in shots.values() if s['name'] != 'profile'}) == 1
    assert all(shots[n].get('anchor') is None for n in ['rest', 'gust-a', 'gust-b', 'repaired'])
    assert all(shots[n]['anchor'] == shots['hole-rest']['anchor'] for n in ['hole-a', 'hole-b'])
    rgb = {n: np.array(Image.open(OUT / f'{code}-{n}.png').convert('RGB'), np.int16) for n in shots}
    clean, gust, second = rgb['rest'], rgb['gust-a'], rgb['gust-b']
    hole, torn, later = rgb['hole-rest'], rgb['hole-a'], rgb['hole-b']
    assert np.array_equal(gust, rgb['repaired']), (code, 'repair did not restore the entire framebuffer')
    x, y = shots['hole-a']['pixel']
    patch = np.s_[y-40:y+41, x-40:x+41]
    assert np.array_equal(torn[patch], later[patch]), (code, 'moving hole core')
    assert changed(clean[patch], hole[patch]) > 5000, (code, 'hole not visible')
    red, green, blue = hole.transpose(2, 0, 1)
    # Sample the newly exposed orange edge, not existing flags or timber.
    rim = (red > green * 1.5) & (red > blue * 1.5) & (red > 130) & (delta(clean, hole) > 25)
    assert rim.sum() > 500 and delta(torn, later)[rim].max() <= 2, (code, 'moving red rim')
    assert min(changed(clean, gust), changed(gust, second), changed(torn, later)) > 1000
    metrics = dict(design=int(code), calls=shots['rest']['calls'], triangles=shots['rest']['triangles'],
                   windVsRestPx=changed(clean, gust), gustPhasePx=changed(gust, second),
                   cutVsRestPx=changed(clean, hole), tornPhasePx=changed(torn, later),
                   rimPixels=int(rim.sum()), rimMaxChannelDelta=int(delta(torn, later)[rim].max()),
                   repairedPixelsDifferent=int((delta(gust, rgb['repaired']) != 0).sum()))
    summary.append(metrics)
    y0 = 85 + row * 263
    plots = [rgb['profile'], gust, torn, np.minimum(255, 6 * abs(torn - later))]
    for j, data in enumerate(plots):
        tile = Image.fromarray(data.astype('uint8')).resize((400, 225), Image.Resampling.LANCZOS)
        board.paste(tile, (16 + j * 408, y0))
    text.text((16, y0 + 231), f"{code}   {design['name']}", font=small, fill='#cde6f0')
    text.text((424, y0 + 231), f"{metrics['gustPhasePx']:,} pixels changed between gusts", font=small, fill='#b2c8d8')
    text.text((832, y0 + 231), 'Repaired: identical to the intact gust', font=small, fill='#9ddbd1')
    text.text((1240, y0 + 231), f"{metrics['tornPhasePx']:,} pixels changed; centre fixed", font=small, fill='#b2c8d8')
board.save(OUT / 'review.jpg', quality=95, subsampling=0)
(OUT / 'pixels.json').write_text(json.dumps(summary, indent=2))
print('All 4 hulls: fixed aperture and rim, moving broken cloth, bit-identical repaired frame, unchanged draw counts.')
clip = OUT / '24-gust-impact.mp4'
if clip.is_file():
    frames = subprocess.check_output(['ffmpeg', '-v', 'error', '-i', str(clip), '-an', '-vf',
        r'select=eq(n\,12)+eq(n\,55)+eq(n\,56)+eq(n\,100),scale=640:360,tile=2x2',
        '-frames:v', '1', '-f', 'image2pipe', '-vcodec', 'png', 'pipe:1'])
    Image.open(BytesIO(frames)).convert('RGB').save(OUT / '24-clip-review.jpg', quality=94)
