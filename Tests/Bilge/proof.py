"""Optional contact sheet of the real Flight frames, with captions from bilge.json."""
import json
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont


def sheet(folder):
    report = json.loads((folder / 'bilge.json').read_text(encoding='utf-8'))
    if not report['passed'] or report['errors'] or report['viewport'] != dict(width=1280, height=800):
        raise ValueError('Expected a passing 1280x800 Bilge run')
    frames = {c['label']: c for c in report['checkpoints']}
    timings = {t['label']: t['actual'] for t in report['timings']}
    board = Image.new('RGB', (1384, 1066), '#051120')
    pen = ImageDraw.Draw(board)
    white, dim, blue, gold = '#f5f3ed', '#b8cddb', '#6be4d4', '#ffcc7e'

    def label(x, y, value, size=19, color=white):
        pen.text((x, y), value, fill=color, font=ImageFont.load_default(size=size), anchor='lt')

    def shot(file, x, y, w, crop=None):
        if file not in report['screenshots']:
            raise ValueError(file)
        with Image.open(folder / file) as source:
            frame = source.crop(crop) if crop else source
            h = round(frame.height * w / frame.width)
            board.paste(frame.resize((w, h), Image.Resampling.LANCZOS), (x, y))

    label(36, 29, 'Keel crawlway   /   Secondhand Ghost 24', 34)
    label(1102, 37, f'STAGE J    /    {folder.name}', 16, blue)
    label(36, 83, 'Starboard 1 solar laser. Two identical keel breaches. Each time the captain pressed R from the lower deck.', 21, dim)
    for x, stage, title, advice, placement, accent in [
        (36, 'stock', 'Stock    /    routed outside', '02-stock-needs-eva.png', '03-stock-eva.png', gold),
        (708, 'crawlway', 'Fitted    /    stayed below', '07-crawlway-available.png', '08-cabin-placement.png', blue),
    ]:
        label(x, 138, title, 25, accent)
        shot(advice, x, 179, 640, (480, 84, 800, 116))
        shot(placement, x, 251, 640)
        robot = frames[stage + ' / robot starts']
        label(x, 672, f"At handoff: {robot['berth']}   /   {robot['tank']:.1f} s suit", 19, accent)
        label(x, 708, f"{timings[stage+' placement']:.3f} s placement   +   {timings[stage+' autonomous']:.3f} s hands free", 21)
    pen.line((36, 758, 1348, 758), fill='#2f485a', width=2)
    seal = frames['crawlway / completed away']
    restored = frames['Skin repaired / no damage']
    label(36, 786, f"Cabin seal: {seal['hull']}% structure. Keel EVA restored {restored['hull']}%. The crawlway remained fitted.", 23)
    for x, title, file, y in [
        (36, 'After seal', '10-exterior-still-required.png', 527),
        (480, 'Back at Anchorage', '13-return-fitted.png', 447),
        (924, 'New solo voyage', '15-solo-reloaded.png', 447),
    ]:
        label(x, 851, title, 20, gold)
        shot(file, x, 892, 424, (799, y, 1117, y+42))
    fit = frames['private return / fitted']
    price = frames['private / stock offer']['credits'] - fit['credits']
    label(36, 984, f"Shipwright: {price} cr spent, {fit['credits']} cr left. Private return and separate solo reload tested via the market.", 19, dim)
    label(36, 1021, 'HUD crops and placement frames from the adjacent PNGs. Times measured at meter changes; see bilge.json.', 16, dim)
    board.save(folder / 'comparison.png')
    print(folder / 'comparison.png')


if __name__ == '__main__':
    root = Path(__file__).resolve().parents[2] / 'Evidence' / 'Bilge'
    folder = (root / sys.argv[1]).resolve()
    if folder.parent != root or not folder.name.startswith('run-'):
        raise ValueError('Pass the run-... directory name, not a path outside Evidence/Bilge')
    sheet(folder)
