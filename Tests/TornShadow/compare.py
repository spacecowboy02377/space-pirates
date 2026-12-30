"""Verify a matched offline A/B and lay out native-resolution crops, without redrawing any pixels."""
import json
from pathlib import Path
import re
import sys
from PIL import Image, ImageDraw, ImageFont

BASE = Path(__file__).resolve().parents[2] / 'Evidence/TornShadow'
names = sys.argv[1:] or ['frozen', 'fixed']
if not __debug__ or len(names) != 2 or not all(re.fullmatch(r'[A-Za-z0-9][\w-]*', n) for n in names):
    raise SystemExit('python -B Tests/TornShadow/compare.py [before-name after-name]')
old, new = [BASE / n for n in names]
a, b = [json.loads((d / 'result.json').read_bytes()) for d in (old, new)]
for k in ('assets', 'site', 'renderer', 'three', 'chrome', 'contacts', 'managed', 'submissions'):
    assert a[k] == b[k], k
assert not a['errors'] and not b['errors'] and len(b['assets']) == 39
assert a['inputs'].keys() == b['inputs'].keys()
assert [k for k in a['inputs'] if a['inputs'][k] != b['inputs'][k]] == ['Playtest/src/ships.js']
assert a['inputs']['Playtest/src/ships.js'] == '0c64cc66c7e1106d7a1d454753c516445a66c5db083e385ba53e412d8d8bd74b'
assert b['peak'] == len(b['depthKeys']) == 1
for key, count in [('rows', 40), ('split', 3), ('hull', 2)]:
    assert len(a[key]) == len(b[key]) == count
    for before, after in zip(a[key], b[key]):
        assert not before['ok'] and after['ok']
        for f in ('name', 'design', 'far', 'loss', 'size', 'range', 'holes', 'alphaHash', 'calls', 'triangles'):
            assert before.get(f) == after.get(f), (key, f)
        if key != 'split':
            assert before['mapHash'] != after['mapHash'] and before['restored'] and after['restored']
            assert not after['blocked'] and not after.get('excess')
        else:
            assert before['wrong'] and not after['wrong']
for label, capture in zip(names, [a, b]):
    print(label, {k: sum(r[k] for r in capture['rows']) for k in ('holes', 'blocked', 'lit', 'excess', 'restored')})
    print('Full hull:', [(r['size'], r['holes'], r['lit'], r['blocked']) for r in capture['hull']])
print('Matched inputs, camera masks, restores and work counts. 45 failures -> 45 passes.')

out = Image.new('RGB', (1392, 816), '#0d1623')
pen = ImageDraw.Draw(out)
def label(x, y, text, size=18, color='#f4f6ff', bold=False):
    font = ImageFont.truetype('C:/Windows/Fonts/' + ('seguisb.ttf' if bold else 'segoeui.ttf'), size)
    pen.text((x, y), text, fill=color, font=font)
label(32, 14, 'Solar Cutthroats   /   Light through torn curtains', 30, bold=True)
label(32, 60, 'Flight  ·  Three r174  ·  Offline WebGL 2 / SwiftShader  ·  Black blocks sunlight. White depth-mask pixels transmit it.', 18, '#b9cce2')
columns = [('Camera at impact', new, 1, 0), ('04.4 receiver', old, 1, 2), ('Fixed depth mask', new, 1, 1),
           ('Fixed receiver', new, 1, 2), ('Receiver after repair', new, 2, 2)]
for i, (text, *_rest) in enumerate(columns):
    label(32 + 268*i, 106, text, 19, '#f3b68c' if i == 1 else '#86e6d8' if i == 3 else '#e2ecff', True)
for j, (file, title) in enumerate([('hull.png', '02  Keelwing   /   Fore port wing with crossing rigging   /   Full hull, Cinema sun, 256 × 256 crop'),
                                   ('proof.png', '24  Secondhand Ghost   /   PixelSkull   /   Isolated moving curtain, normal-aligned light')]):
    top = 176 + 320*j
    label(32, top-32, title, 17, '#b9cce2')
    for i, (_, folder, col, row) in enumerate(columns):
        im = Image.open(folder / file); assert im.size == (904, 852)
        x, y = 120+256*col, 72+256*row
        out.paste(im.crop((x, y, x+256, y+256)), (32+268*i, top))
label(32, 768, 'Same aperture and geometry. The light passes between the spars; their shadows remain. Repair restores the original shadow.', 18, '#b9cce2')
dest = new / 'comparison.png'
if dest.exists():
    assert Image.open(dest).convert('RGB').tobytes() == out.tobytes(), 'Different plate; use a fresh capture name'
else:
    out.save(dest)
print(dest)
