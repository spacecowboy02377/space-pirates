"""Optional QA plate: orthographic projections of the shipped mesh triangles, not concept art."""
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from geometry import load
from verify import EVIDENCE, OUTPUT

S = 2
BG, GRID, TEXT, DIM = '#0a111d', '#223448', '#ecf5ff', '#a5b9d0'
GUN, ION, SAIL, DECK, BOX = '#ffbe50', '#4af6ff', '#ee92ff', '#8ff7ab', '#ff6f77'


def text(pen, xy, label, px, color=TEXT):
    font = Path('C:/Windows/Fonts') / ('seguisb.ttf' if px >= 20 else 'segoeui.ttf')
    pen.text(tuple(x * S for x in xy), label, fill=color, font=ImageFont.truetype(str(font), px * S))


def panel(meshes, ship, view):
    # Horizontal axis, vertical axis, depth, projected origin, pixels/metre and clipped canvas.
    i, j, k, ox, oy, scale, width, height = {
        'profile': (2, 1, 0, 216, 249, 8, 546, 389),
        'drive': (0, 1, 2, 205, 119, 33, 410, 330),
        'plan': (2, 0, 1, 310, 175, 12, 785, 350),
    }[view]
    img = Image.new('RGB', (width*S, height*S), BG)
    d = ImageDraw.Draw(img)
    matrix = np.eye(3)[[i, j]].T * np.array([1, 1 if view == 'plan' else -1]) * scale * S
    origin = np.array([ox, oy]) * S
    project = lambda p: tuple(p @ matrix + origin)
    for axis, size, offset in ((0, width, ox), (1, height, oy)):
        for t in range(offset % (scale*5), size, scale*5):
            line = (t*S,0,t*S,height*S) if not axis else (0,t*S,width*S,t*S)
            d.line(line, GRID if t == offset else '#142233', S)
    # Draw projected surfaces in approximate depth order; only the exported geometry is used.
    tris, colors = [], []
    palette = {'iron':'#2e4159', 'brass':'#8593a2', 'inset':'#475d72', 'deck':'#53677e',
               'shell':'#607992', 'ion':'#3098b4', 'flux':'#205e82', 'lamp':'#90a8c2'}
    for m in meshes.values():
        if view == 'plan' and m.group.endswith('Sail'):
            continue
        if view == 'drive' and m.group not in ('Stern', 'Drive', 'Keel'):
            continue
        t = m.p[m.f]
        visible = ((t @ matrix + origin).max(1) >= 0).all(1) & ((t @ matrix + origin).min(1) < img.size).all(1)
        t = t[visible]
        if view == 'drive':
            t = t[t[:, :, 2].min(1) < -16.5]
        color = '#6d4e81' if m.name.startswith('Curtain_') else palette.get(m.name.split('_')[-1], '#526177')
        tris.append(t)
        colors.extend([color] * len(t))
    mesh = np.concatenate(tris)
    order = np.argsort(mesh[:, :, k].mean(1) * (-1 if view == 'drive' else 1))
    coords = (mesh @ matrix + origin).reshape(-1, 6).round().astype(int).tolist()
    for ix in order:
        d.polygon(coords[ix], colors[ix])

    def dot(a, color, r=4, length=0):
        c = np.array(a['center'])
        x, y = project(c)
        if length:
            d.line([(x,y), project(c + np.array(a['direction']) * length)], color, 2*S)
        r *= S
        d.ellipse((x-r,y-r,x+r,y+r), color, BG, S)

    if view == 'profile':
        for a in ship['sails']:
            lo, hi = a['min'], a['max']
            corner = project(np.array([0, hi[1], lo[2]]))
            opposite = project(np.array([0, lo[1], hi[2]]))
            d.rectangle([corner, opposite], outline=BOX, width=S)
        for a in ship['sails']:
            dot(a, SAIL, 6)
        for a in ship['sailHits']:
            dot(a, TEXT, 3)
    elif view == 'drive':
        for a in ship['drives']:
            if 'slats' in a:
                for slat in a['slats']:
                    x,y = project(np.array(slat['center']))
                    w,h = np.array(slat['size']) * scale * S / 2
                    d.rectangle([x-w,y-h,x+w,y+h], outline=ION, width=S)
            else:
                x,y = project(np.array(a['center']))
                r = a['size'][0] * scale * S / 2
                d.ellipse([x-r,y-r,x+r,y+r], outline=ION, width=S)
            dot(a, ION, 5)
        for a in ship['driveExtras']:
            dot(dict(center=a.get('exit', a['center'])), ION, 3)
    else:
        for a in ship['guns'] + [ship['lance']]:
            dot(a, GUN, 4, 2.1)
        for a in ship['trim']:
            dot(a, ION, 4, 1.6)
        for a in ship['drives']:
            dot(a, ION, 4, 3)
        deck = ship['deck']
        for a in [deck['helm'], deck['boarding'], deck['spawn'], *deck['lookouts']]:
            dot(a, DECK, 4)
    return img


def main():
    fleet = json.loads(OUTPUT.read_bytes())
    out = Image.new('RGB', (1840*S, 1920*S), BG)
    pen = ImageDraw.Draw(out)
    text(pen, (30, 14), 'Fleet anchor audit', 34)
    text(pen, (355, 26), 'Rest pose  /  metres  /  grid every 5 m  /  bow right in profile and plan  /  starboard down in plan', 18, DIM)
    labels = [(30,'Curtain center',SAIL),(195,'Aim sample',TEXT),(332,'Curtain bounds',BOX),
              (606,'Drive mouths',ION),(1030,'Gun / lance',GUN),(1188,'Drive / trim',ION),(1344,'Deck stations',DECK)]
    for x,label,color in labels:
        text(pen, (x, 73), label, 18, color)
    for row, (key, ship) in enumerate(fleet.items()):
        top = 110 + row*447
        pen.line((30*S,top*S,1805*S,top*S), GRID, 2*S)
        text(pen, (30, top+7), f"{key}    {ship['name']}", 23)
        x,y,z = ship['drives'][1]['center']
        text(pen, (606, top+10), f'Stern    ±{x:.3f}    {y:.3f}    {z:.3f}', 19, DIM)
        text(pen, (1030, top+10), f"Plan    /    {ship['source']}    /    {ship['guns'][0]['kind']}", 19, DIM)
        meshes = load(key)
        for view,x,dy in [('profile',30,47),('drive',590,63),('plan',1030,66)]:
            out.paste(panel(meshes,ship,view), (x*S,(top+dy)*S))
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    out.resize((1840,1920), Image.Resampling.LANCZOS).save(EVIDENCE / 'layout.png')
    print(EVIDENCE / 'layout.png')


if __name__ == '__main__':
    main()
