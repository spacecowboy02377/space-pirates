"""Offline verification and 1:1 contact sheets for captured Stage-P raids."""
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2] / 'Evidence' / 'RepairSight'
RAID = ROOT / 'raid-zWVIBS'
WING = ROOT / 'wing-rJfUnF'
SIZE = 1366, 768
W, H = 464, 268
PAD, GUTTER, TOP, STRIP = 22, 12, 87, 44
WIDTH = 2 * PAD + 3 * W + 2 * GUTTER
HEIGHT = TOP + (H + STRIP + GUTTER) * 3 + 24


def load(folder):
    r = json.loads((folder / 'run.json').read_text('utf-8'))
    assert r['source'] == 'Stage-P' and r['mode'] == 'Solo Raid'
    assert r['origin'] == 'http://127.0.0.1:39491' and not r['errors']
    assert all(r[k] for k in ('finished', 'left', 'released', 'removedDisposable'))
    assert not Path(r['saves']).parent.exists()
    frames = [e for e in r['events'] if 'file' in e]
    by_name = {Path(f['file']).stem: f for f in frames}
    assert len(by_name) == len(frames) == len(list(folder.glob('*.jpg')))
    for f in frames:
        with Image.open(folder / f['file']) as im:
            assert im.format == 'JPEG' and im.size == SIZE
            im.load()
    print(folder.name, len(frames), 'frames decoded; no browser errors; exited and cleaned')
    return r, by_name


def verify():
    main, a = load(RAID)
    wing, b = load(WING)
    assert main['saves'] != wing['saves']
    assert all(main[k] == wing[k] for k in ('bundle', 'dll', 'browser', 'graphics', 'viewport'))
    assert 'Hull sealed' in a['09-membrane']['log'] and 'Hull −6 OUTER SKIN' in a['10-docket']['choices']
    assert 'Hull restored' in a['24-twin-free']['log']
    assert 'Close airlock' in a['13-airlock']['guide'] and 'LOWER DECK' in a['14-second-keel']['berth']
    assert 'LOWER DECK' in a['08-refill']['berth'] and 'LOWER DECK' in a['19-cabin-blind']['berth']
    assert all('Keel restored' in a[n]['log'] for n in ('17-far-reach', '29-restored'))
    assert not a['15-far-landing']['scopeOrange']['count']
    assert 'Keel breached' in a['15-far-landing']['log']
    assert 'Seal Bow' in a['16-halfway']['advice'] and a['16-halfway']['scopeOrange']['count']
    assert b['w02-pair-panel']['choices'].count('Keel −6 AIR LEAK') == 2
    assert 'E Patch Keel' in b['w03-first-free']['guide'] and not b['w03-first-free']['scopeOrange']['count']
    assert 'ForeSail damaged' in b['w07-lower-tear']['log']
    assert all(k in b['w09-fore-reach']['guide'] for k in ('E Patch Fore curtain', 'R patch'))
    assert 'Approach Stern' in b['w10-route']['advice']
    assert b['w11-fore-panel']['choices'].count('Fore curtain −16 EXPOSED') == 2
    assert 'Fore curtain −16 FILLING' in b['w13-fore-working']['choices']
    assert 'ForeSail restored' in b['w18-restored']['log']
    for frames, names in ((a, ['02-inner', '07-keel', '12-outer', '17-far']),
                          (b, ['w03-first', 'w04-second', 'w12-fore'])):
        for n in names:
            assert 'E Patch' in frames[n + '-reach']['guide']
            assert 'DEPLOYING TOOL' in frames[n + '-engage']['meterText'].upper()
            assert 'HANDS FREE' in frames[n + '-free']['meterText'].upper()
    def gap(name):
        left, _, right, _ = a[name]['scopeOrange']['box']
        return abs((SIZE[0] - left - right) / 2)
    gaps = [gap(n) for n in ('05-keel-entry', '06-keel-after-A', '07-keel-reach')]
    assert gaps[1] > gaps[0] > gaps[2]
    assert gap('01-cabin-entry') > gap('02-inner-reach')
    print('Keel |orange tag midpoint − screen centre| in px (pre-capture):', gaps)
    print('Keel midway orange bounds:', a['16-halfway']['scopeOrange']['box'])
    print('Verified Hull, Keel and ForeSail; R versus E; both return paths.', len(a) + len(b), 'frames.')
    return gaps


def sheet(name, title, sub, cells, footer):
    page = Image.new('RGB', (WIDTH, HEIGHT), '#08121c')
    pen = ImageDraw.Draw(page)
    def label(x, y, text, face, points, color, room):
        font = ImageFont.truetype('C:/Windows/Fonts/' + face + '.ttf', points)
        assert pen.textlength(text, font=font) < room, text
        pen.text((x, y), text, fill=color, font=font, anchor='lt')
    label(PAD, 17, title, 'segoeuib', 30, '#f3f5f8', WIDTH - 510)
    label(PAD, 57, sub, 'segoeui', 17, '#b5c9d9', WIDTH - 75)
    label(WIDTH - 407, 24, 'STAGE-P   /   SOLO RAID   /   HIGH   /   1366×768', 'consola', 14, '#83d9d0', 407)
    assert len(cells) == 9
    for i, (frame, left, top, note) in enumerate(cells):
        x = PAD + (i % 3) * (W + GUTTER)
        y = TOP + (i // 3) * (H + STRIP + GUTTER)
        assert 0 <= left <= SIZE[0] - W and 0 <= top <= SIZE[1] - H
        folder = WING if frame.startswith('w') else RAID
        with Image.open(folder / (frame + '.jpg')) as original:
            page.paste(original.crop((left, top, left + W, top + H)), (x, y))
        pen.rectangle((x, y + H, x + W - 1, y + H + STRIP - 1), fill='#112536')
        label(x + 12, y + H + 15, frame.split('-')[0].upper(), 'consola', 16, '#f7c686', 38)
        label(x + 58, y + H + 13, note, 'segoeuib', 16, '#e4eff8', W - 64)
    label(PAD, HEIGHT - 21, footer, 'segoeui', 14, '#adc4d6', WIDTH - 2 * PAD)
    out = ROOT / name
    page.save(out, optimize=True)
    with Image.open(out) as check:
        assert check.size == page.size
        check.verify()
    print(name, out.stat().st_size, 'bytes')


if __name__ == '__main__':
    gaps = verify()
    sheet('Hull-Keel.png', '01   Hull access and keel navigation',
          'Silk Knife  /  Cabin → outer skin → hatch. The middle row uses the same crop throughout. The last row follows a separate, forward keel hit.', [
        ('02-inner-reach', 441, 365, 'E at the leaking cabin wall'),
        ('12-outer-reach', 413, 365, 'After sealing: E at OUTER SKIN'),
        ('13-airlock', 497, 365, 'E at the hatch returns below'),
        ('05-keel-entry', 297, 270, f'Leak to the left · gap {gaps[0]:g} px'),
        ('06-keel-after-A', 297, 270, f'A moves away · gap {gaps[1]:g} px'),
        ('07-keel-reach', 297, 270, f'D then W brings E into reach · {gaps[2]:g} px'),
        ('15-far-landing', 313, 237, 'Entry: old robot, no pin for new leak'),
        ('16-halfway', 451, 0, 'New leak under EVA and Bow advice'),
        ('17-far-free', 442, 226, 'Robot beyond the bow; 2 returns to cabin')],
        '1:1 crops   /   Gap = horizontal distance from orange tag bounds midpoint to screen centre sampled just before capture, not distance in game.   /   Source: raid-zWVIBS')
    sheet('Wing-Crowding.png', '02   Where the tool goes',
          'Keelwing  /  A lower fore tear, an unattended stern leak and two equal keel hits. The final panel shows a separate collision on Silk Knife.', [
        ('w07-lower-tear', 557, 283, 'Keel EVA: a tear but no deck direction'),
        ('w09-fore-reach', 456, 365, 'Deck: E Patch Fore curtain / R patch'),
        ('w10-route', 456, 42, 'R routes the captain to Stern instead'),
        ('w12-fore-free', 467, 278, 'Back with W, then E: deck robot active'),
        ('w14-under-wing', 557, 283, 'Keel EVA: same tear, robot hidden'),
        ('w15-at-tear', 240, 261, 'Helm: cyan tool at lower sail edge'),
        ('w02-pair-panel', 808, 335, 'Two Keel −6 leaks with the same name'),
        ('w03-first-free', 447, 365, 'FILLING hides LEAK; E still offered'),
        ('29-restored', 414, 235, 'Bow: LEAK printed over FILLING')],
        '1:1 crops   /   W = wing-rJfUnF; 29 = raid-zWVIBS. Compare W06 before the hit and W18 after restoration. Full frames and input logs are in the source folders.')
