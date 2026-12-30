"""A private match lesson and contact sheet from an extracted Flight 04.5 player."""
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
DEST = EVIDENCE/'Release045'
VOYAGE = EVIDENCE/'PortProof/voyages-swlzs17z'
SIGNAL = EVIDENCE/'GunSignal/run-fz3hza3w'
CLICK = EVIDENCE/'TriggerGuard/click-_8u7azem'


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


def harbour():
    party = load(DEST/'HostUI', 'party.json')
    setup = load(DEST/'Berths', 'berths.json')
    assert setup['ok'] and not setup['errors'] and setup['closed'] and not setup['short']
    assert party['ok'] and not party['errors'] and party['released'] and party['ships'][0] == 1
    assert party['served'] == setup['served'] and setup['program'] == party['program']
    assert party['served']['flight.js'] == load(DEST, 'Release.json')['current']['retail']['flight.js']
    rows = {(r['design'],r['count']):r['seen'] for r in setup['rows'] if r['released']}
    assert set(rows) == {(design,n) for design in (2,5,10,24) for n in range(3,13)}
    assert rows[24,12]['crew'] == 12 and rows[24,12]['hired'] == 11
    page = Image.new('RGB', (1536, 1152), NIGHT)
    d = ImageDraw.Draw(page)
    evidence = []
    pins = {
        'Berths/24-12': '7bd74b2fbb698887f8c9ba52be3f97c7ca08f3c874343bbf3054ce23049d4ce5',
        'HostUI/helm': '27d3847c4c0cb061fa70c4690aa1c7df535a4ebba18dbafa587a149439576565',
        'HostUI/watch': '16e018b98962016e2573b4e4dd93134e46d5b74fa90368b56a3da7621739504e',
    }

    def clip(name, rect, pos):
        src = DEST/(name+'.png')
        assert sha256(src.read_bytes()).hexdigest() == pins[name]
        with Image.open(src) as image:
            assert image.size == ((1536,864) if name.startswith('Berths') else (1280,800))
            piece = image.convert('RGB').crop(rect)
            page.paste(piece, pos)
            x, y = pos
            evidence.append(((x, y, x+piece.width, y+piece.height), piece.tobytes()))

    def text(x, y, width, lines):
        for n, line in enumerate(lines):
            label(d, x, y+33*n, 23, line, width, PALE, 'georgia')

    def rule(y):
        d.line((48, y, 1487, y), fill=LINE, width=2)
        d.line((48, y, 120, y), fill=BRASS, width=2)

    label(d, 48, 23, 20, 'SOLAR CUTTHROATS    /    FLIGHT 04.5', 700, BRASS)
    label(d, 1488, 23, 20, 'PRIVATE MATCH   /   STANDALONE HOST', 700, LAGOON, align='ra')
    label(d, 46, 55, 54, 'Find your crew in orbit', 810, PALE, 'georgiab')
    label(d, 1487, 77, 24, 'Join by the ship’s #, not its design.', 600, PALE, 'georgia', 'ra')
    rule(138)
    clip('HostUI/helm', (320, 79, 957, 598), (48, 163))
    label(d, 726, 164, 23, '01   /   OPEN THE HARBOUR', 730, LAGOON)
    text(726, 204, 755, [
        'One PC runs HOST.cmd. Choose its private IPv4 address,',
        'a TCP port, Raid or Free sail, and a code just for this match.',
        'Keep the console open. Enter ends the match for everyone.',
    ])
    d.line((726, 322, 1487, 322), fill=LINE)
    label(d, 726, 346, 23, '02   /   LAUNCH THE FIRST SHIP', 742, LAGOON)
    text(726, 384, 756, [
        'Open PLAY.cmd, choose Join crew and enter the match details.',
        'To start a new ship choose Captain a rival ship, even if it’s first.',
    ])
    clip('Berths/24-12', (66, 460, 560, 684), (726, 467))
    label(d, 1248, 475, 21, 'STARTING CREW', 238, BRASS)
    text(1248, 512, 240, ['3–12 including you.', 'Try four to start.', 'Friends take over', 'from hired hands.'])
    rule(713)
    label(d, 48, 739, 23, '03   /   SHARE THE HUD NUMBER', 660, LAGOON)
    clip('HostUI/helm', (10, 10, 325, 260), (48, 796))
    text(390, 795, 331, ['Hull 24 is the design.', 'Here, the ship is #1.', '', 'Friends select Join by', 'ship number, type 1,', 'then Join voyage.'])
    d.line((745, 743, 745, 1049), fill=LINE)
    label(d, 785, 739, 23, '04   /   CHECK THE ROSTER WITH J', 694, LAGOON)
    clip('HostUI/watch', (789, 199, 1125, 478), (782, 782))
    text(1140, 792, 345, ['In this four-hand crew,', 'Lark took the helm.', 'Drake rejoined as officer.', '', 'If you disconnect, retry', 'in the same tab within', '90 seconds of host time.'])
    rule(1081)
    label(d, 48, 1102, 20, 'Trusted LAN or private VPN only. Traffic is not encrypted.', 818, PALE, 'georgia')
    label(d, 1488, 1106, 18, 'TWO MATCHES   /   UNALTERED 1:1 CROPS', 538, BRASS, align='ra')
    assert len(evidence) == 4 and all(page.crop(box).tobytes() == raw for box,raw in evidence)
    return page


def sheet(images):
    page = Image.new('RGB', (2060, 3100), NIGHT)
    d = ImageDraw.Draw(page)
    label(d, 38, 23, 38, 'Flight 04.5   /   Earth orbit', 1200, PALE, 'georgiab')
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
    for file, page in [('Harbour.png', harbour()), ('Contact.jpg', sheet(frames))]:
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
