"""Compose three illustrated shipyard plates from the transparent studio renders, never concept substitutes."""
import argparse
from functools import lru_cache
from hashlib import sha256
from io import BytesIO
import json
from math import cos, pi, sin
from pathlib import Path
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageOps

HERE = Path(__file__).resolve().parent
ART = HERE.parents[1] / 'Art'
OUT = ART / 'FittedFleet'
PROOFS = OUT / 'Plates'
BASE = '#06121c'
GOLD = '#f4c98e'
INK = '#f6eedf'
MUTED = '#a0bac3'
LINE = '#385062'
CYAN = '#86d8cf'
TYPE = 'GARA.TTF'
MONO = 'consola.ttf'
DETAILS = json.loads((HERE / 'views.json').read_bytes())
KINDS = {'Fleet':('I', 'The fitted fleet', 'FOUR ORBITAL PRIVATEERS', 'AS FITTED     /     FRAME 000'),
         'Castings':('II', 'Figureheads & devices', 'BOW AND STERN STUDIES', 'RAISED TRIM     /     SELECTED DETAILS'),
         'Breakup':('III', 'At the breaking point', 'SEVEN MOVING SECTIONS', 'T + 07.0 S     /     FRAME 210')}


@lru_cache(None)
def face(size, family=TYPE):
    return ImageFont.truetype(str(Path('C:/Windows/Fonts') / family), size)


def label(draw, at, text, px, color=INK, *, mono=False, end=False, width=None):
    f = face(px, MONO if mono else TYPE)
    anchor = 'rm' if end else 'lm'
    a,b,c,d = draw.textbbox(at,text,font=f,anchor=anchor)
    if width and c-a > width:
        raise ValueError(f'Type exceeds measure: {text} {c-a} > {width}')
    draw.text(at, text, font=f, fill=color, anchor=anchor)


def point(center, radius, angle):
    return tuple(round(a + radius*b) for a,b in zip(center, [sin(angle), -cos(angle)]))


def star(draw, center):
    x,y = center
    for r in (35,43):
        draw.ellipse((x-r,y-r,x+r,y+r), outline='#a58d69', width=2)
    for i in range(8):
        angle = pi*i/4
        tip = point(center, (61 if i%2 == 0 else 37), angle)
        a = point(center, 14, angle-pi/8)
        b = point(center, 14, angle+pi/8)
        draw.polygon([a,tip,center], fill=GOLD)
        draw.polygon([b,tip,center], outline=GOLD, width=2)
    draw.ellipse((x-5,y-5,x+5,y+5), fill=INK)


@lru_cache(1)
def night():
    y,x = np.mgrid[-1:1:1008j, -1:1:1504j].astype('f')
    vignette = np.exp(-1.65*(x**2+.92*(y-.07)**2))
    rgb = np.array([6,17,27], 'f') + vignette[:,:,None]*np.array([25,42,51],'f')
    im = Image.fromarray(np.rint(rgb).astype('uint8'))
    draw = ImageDraw.Draw(im)
    for i in range(180):
        angle = i*pi/90
        draw.line([point((752,546),389,angle), point((752,546),389+([4,8,14,8,4][i%5] if i%15 else 24),angle)],fill='#2f4a5b',width=1 if i%15 else 2)
    draw.ellipse((363,157,1141,935),outline='#2b4558')
    return im


def panel(code):
    bg = night().copy()
    d = ImageDraw.Draw(bg)
    rng = random.Random(int(code))
    for _ in range(390):
        x,y = rng.randint(2,1502),rng.randint(123,1001)
        intensity = rng.choice((38,42,45,58,69,86))
        d.point((x,y), fill=(intensity,intensity+16,intensity+24))
        if intensity == 86:
            d.point((x,y+1),fill='#405466')
            d.point((x+1,y),fill='#334e63')
    return bg


def page(name):
    number, title, sub, mark = KINDS[name]
    book = Image.new('RGB',(3200,2380),BASE)
    d = ImageDraw.Draw(book)
    star(d,(143,106))
    label(d,(240,64),'S O L A R   C U T T H R O A T S',26,GOLD,mono=True)
    label(d,(235,131),title,78)
    label(d,(3120,77),'SHIPYARD   /   PLATE '+number,26,GOLD,mono=True,end=True)
    label(d,(3120,131),sub,30,MUTED,mono=True,end=True)
    d.line((80,186,3120,186),fill='#877253',width=2)
    d.line((80,2267,3120,2267),fill=LINE,width=2)
    label(d,(80,2319),'EARTH ORBIT     /     3000 AD',24,CYAN,mono=True)
    label(d,(3120,2319),mark,24,MUTED,mono=True,end=True)
    return book


def include(book, rect, file, index, *, close=False):
    with Image.open(file) as im:
        left,top,wide,tall = rect
        # Preserve the whole silhouette; spare transparent pixels on the perimeter aren't ballast.
        if not close:
            im = im.crop(im.getbbox())
        image = ImageOps.contain(im, (wide,tall), Image.Resampling.LANCZOS)
        x,y = left + (wide-image.width)//2, top + (tall-image.height)//2
        book.paste(image, (x,y), image)
        index[file.name] = {'sha256':sha256(file.read_bytes()).hexdigest(), 'rect':[x,y,x+image.width,y+image.height]}


def draw_ship(book, name, item, n, index):
    code = f"{item['design']:02d}"
    x,y = 80+1536*(n%2),206+1040*(n//2)
    book.paste(panel(code), (x,y))
    draw = ImageDraw.Draw(book)
    label(draw,(x+31,y+53),code,35,GOLD,mono=True)
    draw.line((x+100,y+35,x+100,y+70),fill='#866947',width=2)
    label(draw,(x+132,y+53),item['name'],54,width=810)
    label(draw,(x+1473,y+53),item['role'],25,CYAN,mono=True,end=True,width=515)
    draw.line((x+30,y+102,x+1474,y+102),fill=LINE)
    if name=='Castings':
        for i,(mode,view) in enumerate(DETAILS[code].items()):
            l = x+24+i*738
            include(book,(l,y+126,718,780),OUT/'Renders'/f'{code}_{mode}.png',index,close=True)
            label(draw,(l+4,y+955),view['name'],39,INK,width=500)
            side = 'DRIVE' if mode=='transom' else view['side'].upper()
            label(draw,(l+712,y+955),side,22,GOLD,mono=True,end=True)
        draw.line((x+752,y+126,x+752,y+978),fill=LINE)
    else:
        key = 'beauty' if name=='Fleet' else 'split'
        include(book, (x+54,y+136,1396,824),OUT/'Renders'/f'{code}_{key}.png',index)


def generate(check):
    if not check:
        PROOFS.mkdir(exist_ok=True)
    index = {}
    def store(name, payload):
        path = PROOFS / name
        print(path.name, len(payload), sha256(payload).hexdigest())
        if check:
            if not path.is_file() or path.read_bytes() != payload:
                raise ValueError('Different reproduction: '+name)
        else:
            path.write_bytes(payload)
    fleet = json.loads((ART / 'Shipyard/catalog.json').read_bytes())
    for name in KINDS:
        book = page(name)
        index[name] = {}
        for n,item in enumerate(fleet):
            draw_ship(book,name,item,n,index[name])
        out = BytesIO()
        book.save(out,'JPEG',quality=96,subsampling=0,optimize=True,progressive=True)
        store(name+'.jpg', out.getvalue())
    store('Sources.json', (json.dumps(index, indent=2)+'\n').encode('ascii'))


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--check',action='store_true')
    generate(cli.parse_args().check)
