"""Measure the walk-camera framebuffers and lay out untouched views + 2x crops."""
import json
import math
import sys
from pathlib import Path
from statistics import median

from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parents[2] / 'Evidence/Manometer'
CLIENTS = ('Flight', 'UnityData')


def pixels(image, lens):
    x, y = lens['x'], lens['y']
    w, h = lens['width'], lens['height']
    vx, vy = (lens['tx']-x)/w, (lens['ty']-y)/h
    length = math.hypot(vx, vy)
    teal = orange = brass = 0
    bars = [[], [], []]
    for iy in range(math.floor(y-h*.41), math.ceil(y+h*.41)):
        for ix in range(math.floor(x-w*.41), math.ceil(x+w*.41)):
            dx, dy = (ix+.5-x)/w, (iy+.5-y)/h
            radius = math.hypot(dx, dy)
            r, g, b = image.getpixel((ix, iy))[:3]
            if .33 < radius < .38:
                if g > r+35 and b > r+35:
                    teal += 1
                if dx < -.22 and r > g+55 and g < 155:
                    orange += 1
            # Inside the tick ring, excluding the pin and the counterweight.
            if .15 < radius < .23 and dx*vx+dy*vy > .95*radius*length:
                if r > 145 and g > 95 and r-b > 30:
                    brass += 1
            if abs(dx) < .11:
                # Straighten the two nested V-shaped strokes and sample their dark gap too.
                t = dy + abs(dx)*62/143
                for idx, centre in enumerate((.229, .2755, .322)):
                    if abs(t-centre) < .012:
                        bars[idx].append(.299*r + .587*g + .114*b)
    top, gap, base = (round(median(a)) for a in bars)
    return dict(facePx=round(min(w, h), 1), brass=brass, teal=teal, orange=orange,
                upperY=top, gapY=gap, lowerY=base)


def font(size, bold=False):
    try:
        return ImageFont.truetype('segoeuib.ttf' if bold else 'consola.ttf', size)
    except OSError:
        return ImageFont.load_default(size=size)


def sheet(views):
    columns = [('full', 'Sealed'), ('falling', 'Falling'), ('low-2', 'Low'),
               ('sealed', 'Patched'), ('clear', 'Repressurising'), ('recovered', 'Recovered')]
    canvas = Image.new('RGB', (1280, 1264), '#0b151f')
    canvas.paste(Image.open(OUT/'low-2-HUD.png'), (0, 0))
    d = ImageDraw.Draw(canvas)
    for row, (client, label) in enumerate(zip(CLIENTS, ['FLIGHT  /  WALK CAMERA', 'UNITY DATA  /  MESH + WALK CAMERA REPLAY IN WEBGL, NOT HDRP'])):
        y = 720 + row*270
        d.text((16, y+8), label, font=font(16, True), fill='#94dcd4')
        for i, (name, phase) in enumerate(columns):
            rec = views[name]
            cx, cy = round(rec[client]['x']), round(rec[client]['y'])
            x = 16+i*210
            with Image.open(OUT/f'{name}-{client}.png') as im:
                crop = im.crop((cx-50, cy-45, cx+50, cy+45))
                canvas.paste(crop.resize((200, 180), Image.Resampling.NEAREST), (x, y+36))
            d.text((x, y+222), phase, font=font(16, True), fill='#efdbaf')
            d.text((x, y+244), f"{rec['kpa']:.1f} kPa", font=font(15), fill='#e0ebee')
    canvas.save(OUT/'Proof.png')


def animation(sequence):
    assert Path.cwd().parent == OUT and Path.cwd().name.startswith('probe-')
    assert sequence[0]['kpa'] == sequence[-1]['kpa'] == 100
    assert any(v['low'] and v['kpa'] < 16 for v in sequence)
    assert all(0 < b['frame']-a['frame'] <= 30 for a, b in zip(sequence, sequence[1:]))
    images = []
    for i, reading in enumerate(sequence):
        assert reading['low'] == (reading['kpa'] <= 28)
        with Image.open(f'walk-{i}.png') as crop:
            images.append(crop.convert('RGB').resize((496, 368), Image.Resampling.NEAREST))
    # One snapshot per simulation second. Give the first and last readings a short hold.
    images[0].save(OUT/'Sweep.gif', save_all=True, append_images=images[1:], loop=0,
                   duration=[500]+[100]*(len(images)-2)+[800], optimize=True)
    with Image.open(OUT/'Sweep.gif') as gif:
        assert gif.n_frames >= len(images)-1, 'static recording'


def main():
    data = json.loads((OUT/'views.json').read_text())
    views = {v['id']:v for v in data['views']}
    report = []
    for name, v in views.items():
        assert v['low'] == (v['kpa'] <= 28)
        for client in CLIENTS:
            lens = v[client]
            assert not lens['covered'] and not lens['labels'], (name, client, lens)
            with Image.open(OUT/f'{name}-{client}.png') as im:
                p = pixels(im, lens)
            report.append(dict(view=name, client=client, low=v['low'], **p))
    for sample in report:
        assert sample['facePx'] >= 50 and sample['brass'] >= 8, sample
        assert sample['teal'] >= 45 and sample['orange'] >= 15, sample
        top, gap, base = (sample[k] for k in ('upperY', 'gapY', 'lowerY'))
        if sample['low']:
            assert min(top, base) > gap+35, sample
        else:
            assert max(top, base) < 65, sample
    assert views['full']['kpa'] == views['recovered']['kpa'] == 100
    assert views['recovered']['air'] < views['full']['air']
    assert views['sealed']['low'] and not views['clear']['low']
    (OUT/'readability.json').write_text(json.dumps(report, indent=2)+'\n')
    sheet(views)
    if '--sequence' in sys.argv:
        animation(data['motion'])
    print(f"Verified {len(report)} framebuffers: hand, arcs, low chevrons and clear face; smallest diameter {min(s['facePx'] for s in report)} px.")


if __name__ == '__main__':
    main()
