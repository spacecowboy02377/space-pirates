"""Build and verify a before/after sheet from identical boarding packets. No game-pixel edits."""
from pathlib import Path
import sys
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE.parent / 'Release042'))
from plates import BRASS, LAGOON, LINE, NIGHT, PALE, label, load

OUT = ROOT / 'Evidence/Gallery/Watch.png'
INPUTS = [ROOT / 'Evidence/Sextant' / tag for tag in ('OcclusionB', 'CutB')]
VIEWS = [('02-defend-1280.png', (100, 233, 616, 548)), ('10-cross-1280.png', (382, 253, 898, 568))]


def check():
    old, new = [load(p, 'draw.json') for p in INPUTS]
    assert not old['errors'] and not new['errors']
    assert old['draw'] == new['draw'] and len(old['draw']) == 192
    before, after = [{r['name']: r for r in load(p, 'sight.json')} for p in INPUTS]
    assert before.keys() == after.keys() and len(before) == 28
    for name, row in after.items():
        for role in ('own', 'target'):
            a, b = before[name][role], row[role]
            assert a['id'] == b['id'] and a['full'] == b['full'] > 0
            assert b['vessel'] >= a['vessel'] and b['vessel'] >= .95*b['full']
            assert b['crowded'] >= .5*b['full']
    for key in ('02', '05', '10', '24'):
        for tag, role in (('defend', 'own'), ('cross', 'target')):
            k = f'{key}-{tag}'
            assert before[k][role]['vessel'] < after[k][role]['vessel'] == after[k][role]['full']


def make():
    frame = Image.new('RGB', (1116, 893), NIGHT)
    canvas = ImageDraw.Draw(frame)
    label(canvas, 28, 20, 19, 'SOLAR CUTTHROATS    /    FLIGHT                         TWO CREWS   ·   12 v 12', 1060, BRASS)
    label(canvas, 28, 56, 32, 'Stern watch    /    02   Keelwing', 1060, PALE, 'georgiab')
    for x, tag, colour in [(28, 'BEFORE   /   UPPER GALLERY', BRASS), (572, 'AFTER   /   DECK CUTAWAY', LAGOON)]:
        label(canvas, x, 111, 17, tag, 516, colour)
    label(canvas, 28, 476, 32, 'Boarding target    /    10   Shearwater', 1060, PALE, 'georgiab')
    label(canvas, 28, 851, 16, 'Same packet, camera and HUD. Unscaled WebGL crops, not native Unity captures.', 1060, LAGOON)
    crops = []
    for y, (name, bounds) in zip((143, 518), VIEWS):
        for x, parent in zip((28, 572), INPUTS):
            with Image.open(parent / name) as raw:
                assert raw.size == (1280, 720)
                tile = raw.convert('RGB').crop(bounds)
                canvas.rectangle((x-1, y-1, x+tile.width, y+tile.height), outline=LINE)
                frame.paste(tile, (x, y))
                crops.append(((x, y, x+tile.width, y+tile.height), tile))
    return frame, crops


if __name__ == '__main__':
    check()
    image, boxes = make()
    if not OUT.exists():
        image.save(OUT)
    with Image.open(OUT) as saved:
        assert saved.tobytes() == image.tobytes()
        for area, original in boxes:
            assert saved.crop(area).tobytes() == original.tobytes()
    print('PASS 192 paired layouts, 28 actor masks and 4 unchanged crops:', OUT)
