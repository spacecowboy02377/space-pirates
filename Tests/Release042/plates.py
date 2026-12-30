"""Print a gunner's card and contact sheet from Flight 04.2 evidence. No edits to gameplay pixels."""
import argparse
from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps


ROOT = Path(__file__).resolve().parents[2]
RELEASE = ROOT/'Evidence/Release042'
FRAMES, SIGNAL = RELEASE/'Frames', RELEASE/'Signal'
PALE, BRASS, LAGOON, LINE, NIGHT = '#f4efdf', '#e5bc75', '#79e2d1', '#2d5057', '#07131f'
FRIEZE = [
    'Hull-2 Hull-5 Hull-10 Hull-24',
    'Orbit-2 Orbit-5 Orbit-10 Orbit-24',
    'Launch-2-1600 Launch-5-1366 Launch-10-1280 Launch-24-1920',
    'Launch-2-960 Launch-10-810 Below Market',
    'Chart Mine Delivered Deck',
    'Battery Broadside DamageControl Suit',
    'Prize-Boarding Prize-Terms Prize-Prize Prize-Fleet',
    'Crew-Gunner Crew-Tear Crew-Deploy Crew-Nanites',
    'Crew-Manifest 01-Helm 02-Lookout 03-Match',
    '04-Withdrawn 05-Aligned 06-Fired 07-Torn',
]


def load(folder, file):
    return json.loads((folder/file).read_bytes())


def check_sources():
    refs = load(RELEASE, 'Voyages.json')
    assert refs['ok'] and not refs['warnings'] and refs['cleaned']
    assert {f.name: sha256(f.read_bytes()).hexdigest() for f in FRAMES.iterdir()} == refs['files']
    battle = load(SIGNAL, 'watch.json')
    assert not battle['errors']
    assert load(SIGNAL, 'report.json')['traceSHA256'] == sha256((SIGNAL/'watch.json').read_bytes()).hexdigest()
    views = [point['views'] for point in battle['stages']]
    assert [v['Bishop']['ammo'] for v in views] == [70, 70, 70, 70, 69, 69]
    assert views[1]['Cirrus']['focus'] == views[3]['Bishop']['lock'] == views[4]['Rime']['ship'] == 36
    assert not views[3]['Rime']['wounds'] and views[4]['Rime']['wounds'][0][1:] == [5, 24]
    for f in SIGNAL.glob('*.png'):
        with Image.open(f) as frame:
            assert frame.size == (1440, 810), (f, frame.size)
    actual = {p.stem: p for folder in (SIGNAL, FRAMES) for p in folder.glob('*.png')}
    indexed = [stem for row in FRIEZE for stem in row.split()]
    assert len(indexed) == len(actual) == 40 and set(actual) == set(indexed)
    return actual


def label(draw, x, y, size, text, width, colour=LAGOON, family='consola', align='la'):
    font = ImageFont.truetype(f'C:/Windows/Fonts/{family}.ttf', size)
    assert draw.textlength(text, font=font) <= width, text
    draw.text((x, y), text, fill=colour, font=font, anchor=align)


def card(images):
    image = Image.new('RGB', (1536, 2004), NIGHT)
    d = ImageDraw.Draw(image)
    label(d, 48, 30, 24, 'SOLAR CUTTHROATS    /    FLIGHT 04.2', 780, BRASS)
    label(d, 1488, 30, 24, 'KEELWING   /   PORT BATTERY 1', 550, BRASS, align='ra')
    d.line((48, 73, 1488, 73), LINE, 2)
    label(d, 46, 96, 59, 'Calling a broadside', 1100, PALE, 'georgiab')
    label(d, 48, 183, 27, '01   HELM   /   F  ·  ORDER VOLLEY', 930)
    label(d, 1008, 183, 27, '02   GUN   /   K  ·  MATCH', 480)
    # Whole central helm and complete gunnery panel, cropped to remove the other panels only.
    with Image.open(images['01-Helm']) as helm, Image.open(images['03-Match']) as menu:
        image.paste(helm.crop((330, 94, 1110, 743)).resize((936, 779), Image.Resampling.LANCZOS), (48, 232))
        image.paste(menu.crop((920, 205, 1280, 631)).resize((480, 568), Image.Resampling.LANCZOS), (1008, 232))
    d.rectangle((1008, 829, 1487, 1010), '#0e2432')
    label(d, 1030, 846, 22, 'TARGET  #36   /   FORE CURTAIN', 445, BRASS)
    for i, line in enumerate(['Match copies the target and section.', 'Check your aim and reload. Close K.', 'The gunner decides when to fire.']):
        label(d, 1030, 887+i*36, 24, line, 440, PALE, 'segoeui')
    label(d, 48, 1044, 27, '03   PORT GUN   /   SPACE  ·  FIRE', 870)
    label(d, 1488, 1044, 25, '52 m    /    70 → 69 ROUNDS', 530, BRASS, align='ra')
    with Image.open(images['06-Fired']) as shot:
        image.paste(shot, (48, 1096))
    label(d, 48, 1940, 24, 'Keelwing vs. Secondhand Ghost    /    Four local player sessions    /    Flight captures', 1440, BRASS)
    return image


def contact(images):
    page = Image.new('RGB', (2060, 3100), NIGHT)
    ink = ImageDraw.Draw(page)
    label(ink, 38, 23, 38, 'Flight 04.2   /   Earth orbit', 1200, PALE, 'georgiab')
    label(ink, 2020, 34, 24, 'SOLAR CUTTHROATS     ·     40 PLAYER CAPTURES', 800, BRASS, align='ra')
    for row, group in enumerate(FRIEZE):
        for col, name in enumerate(group.split()):
            x, y = 40 + col*500, 94 + row*299
            with Image.open(images[name]) as frame:
                tile = ImageOps.contain(frame.convert('RGB'), (480, 258), Image.Resampling.LANCZOS)
                page.paste(tile, (x+(480-tile.width)//2, y+(258-tile.height)//2))
            label(ink, x+10, y+263, 20, name, 460, LAGOON if images[name].parent == SIGNAL else BRASS)
    return page


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='rebuild in memory and check both JPEGs')
    args = parser.parse_args()
    frames = check_sources()
    for name, render in [('Broadside', card), ('Contact', contact)]:
        page = render(frames)
        output = BytesIO()
        page.save(output, 'JPEG', quality=95, subsampling=0, optimize=True)
        data = output.getvalue()
        path = RELEASE/(name + '.jpg')
        if not args.check:
            with path.open('xb') as file:
                file.write(data)
        assert path.read_bytes() == data
        with Image.open(path) as saved:
            saved.load()
            assert saved.size == page.size
        print(name, page.size, len(data), sha256(data).hexdigest())


if __name__ == '__main__':
    main()
