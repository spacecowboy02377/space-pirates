"""A targeting lesson and contact sheet from an extracted Flight 04.3 player."""
import argparse
from hashlib import sha256
from io import BytesIO
from pathlib import Path
import runpy
import sys

from PIL import Image, ImageDraw, ImageOps

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent/'Release042'))
from plates import BRASS, FRIEZE, LAGOON, LINE, NIGHT, PALE, label, load

EVIDENCE = HERE.parents[1]/'Evidence'
DEST = EVIDENCE/'Release043'
VOYAGE = EVIDENCE/'PortProof/voyages-uujh_bus'
SIGNAL = EVIDENCE/'GunSignal/run-nu97lw07'
CLICK = EVIDENCE/'TriggerGuard/click-unk_t96l'


def sources():
    release = load(DEST, 'Release.json')
    digest = release['current']['retail']['flight.js']
    voyage = load(VOYAGE, 'summary.json')
    assert voyage['ok'] and not voyage['warnings'] and voyage['cleaned']
    assert {p.name: sha256(p.read_bytes()).hexdigest() for p in (VOYAGE/'Frames').iterdir()} == voyage['files']
    for trial in [CLICK, SIGNAL]:
        report = load(trial, 'report.json')
        assert report['ok'] and report['hosts']
        assert all(h['portReleased'] and h['servedSha256']['/flight.js'] == digest for h in report['hosts'])
        assert report['traceSHA256'] == sha256((trial/'shots/watch.json').read_bytes()).hexdigest()
    guard = runpy.run_path(str(HERE.parent/'TriggerGuard/trace.py'))
    print(guard['check'](CLICK, False))
    rows = load(CLICK/'shots', 'watch.json')['stages']
    assert [s['views']['Meridian']['lock'] for s in rows] == [34, 36, 36, 36, 36]
    assert not rows[2]['views']['Gale']['wounds'] and rows[-1]['views']['Gale']['wounds'][0][2] == 42
    battle = load(SIGNAL/'shots', 'watch.json')
    views = [s['views'] for s in battle['stages']]
    assert not battle['errors'] and [v['Bishop']['ammo'] for v in views] == [70, 70, 70, 70, 69, 69]
    assert not views[3]['Rime']['wounds'] and views[4]['Rime']['wounds'][0][1:] == [5, 24]
    images = {p.stem: p for path in [VOYAGE/'Frames', SIGNAL/'shots'] for p in path.glob('*.png')}
    order = [key for group in FRIEZE for key in group.split()]
    assert len(order) == len(images) == 40 and set(order) == set(images)
    return images


def lesson():
    page = Image.new('RGB', (1536, 958), NIGHT)
    d = ImageDraw.Draw(page)
    evidence = []

    def clip(seq, rect, pos):
        with Image.open(CLICK/'shots'/(seq+'.png')) as image:
            assert image.size == (1440, 810)
            piece = image.convert('RGB').crop(rect)
            page.paste(piece, pos)
            x, y = pos
            evidence.append(((x, y, x+piece.width, y+piece.height), piece.tobytes()))

    label(d, 48, 23, 21, 'SOLAR CUTTHROATS    /    FLIGHT 04.3', 720, BRASS)
    label(d, 1488, 23, 21, 'HELM     ·     STORM LANCE', 570, LAGOON, align='ra')
    label(d, 46, 51, 57, 'Two ships. One name.', 752, PALE, 'georgiab')
    label(d, 842, 66, 27, 'Check the number before you fire.', 635, PALE, 'georgia')
    for y in (137, 867):
        d.line((48, y, 1487, y), fill=LINE, width=2)
        d.line((48, y, 130, y), fill=BRASS, width=2)
    clip('03-Released', (345, 95, 1093, 631), (48, 160))
    clip('03-Released', (403, 668, 1037, 790), (105, 721))
    for seq, y, title, lines in [
        ('01-Locked', 188, '01   /   HOLD', ['You lock #34 at 76 m.', 'Hold the Storm lance', 'button with the mouse.']),
        ('03-Released', 425, '02   /   RELEASE', ['#34 docks. The lock', 'moves to #36. Let go.', 'Your lance stays ready.']),
        ('04-Fresh', 662, '03   /   NEW CLICK', ['Check #36 at 52 m.', 'Click again. One hit', 'leaves it at 58% hull.']),
    ]:
        clip(seq, (1096, 20, 1420, 161), (842, y))
        label(d, 1193, y-4, 22, title, 292, BRASS)
        for i, line in enumerate(lines):
            label(d, 1193, y+38+i*34, 23, line, 295, PALE, 'georgia')
    for y in (378, 615):
        d.line((842, y, 1487, y), fill=LINE)
    label(d, 48, 894, 23, 'SPACE', 110, LAGOON)
    label(d, 146, 889, 24, 'At the helm, the key fires on press. Releasing it won’t cancel a shot.', 894, PALE, 'georgia')
    label(d, 1488, 895, 19, 'PRIVATE MATCH   /   1:1 CROPS', 376, BRASS, align='ra')
    assert len(evidence) == 5 and all(page.crop(box).tobytes() == raw for box, raw in evidence)
    return page


def sheet(images):
    page = Image.new('RGB', (2060, 3100), NIGHT)
    d = ImageDraw.Draw(page)
    label(d, 38, 23, 38, 'Flight 04.3   /   Earth orbit', 1200, PALE, 'georgiab')
    label(d, 2020, 34, 24, 'SOLAR CUTTHROATS     ·     40 PLAYER CAPTURES', 800, BRASS, align='ra')
    for row, group in enumerate(FRIEZE):
        for col, name in enumerate(group.split()):
            x, y = 40+col*500, 94+row*299
            with Image.open(images[name]) as frame:
                tile = ImageOps.contain(frame.convert('RGB'), (480, 258), Image.Resampling.LANCZOS)
                page.paste(tile, (x+(480-tile.width)//2, y+(258-tile.height)//2))
            colour = LAGOON if images[name].parent == SIGNAL/'shots' else BRASS
            label(d, x+10, y+263, 20, name, 460, colour)
    return page


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='compare in memory; do not replace the originals')
    args = parser.parse_args()
    frames = sources()
    for file, page in [('Two-Ships.png', lesson()), ('Contact.jpg', sheet(frames))]:
        data = BytesIO()
        target = DEST/file
        if target.suffix == '.png':
            page.save(data, 'PNG', optimize=True)
        else:
            page.save(data, 'JPEG', quality=95, subsampling=0, optimize=True)
        blob = data.getvalue()
        if not args.check:
            with target.open('xb') as out:
                out.write(blob)
        assert target.read_bytes() == blob
        with Image.open(target) as saved:
            saved.load()
            assert saved.size == page.size
            if target.suffix == '.png':
                assert saved.tobytes() == page.tobytes()
        print(file, page.size, len(blob), sha256(blob).hexdigest())


if __name__ == '__main__':
    main()
