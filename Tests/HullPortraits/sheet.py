"""Unscaled card impressions plus both client slots against real menu colours."""
from check import IDS, VIEWS, ROOT, SLOTS, pic, slot
from PIL import Image, ImageDraw, ImageFont
import json

HERE = ROOT / 'Evidence/HullPortraits'
TONE = ('#57efff', '#ff89be', '#ff9965', '#c899ff')
GOLD, CREAM, STEEL = '#f4c98a', '#f6f1e4', '#a9bbc8'


def face(name, size):
    try:
        return ImageFont.truetype(name+'.ttf', size)
    except OSError:
        return ImageFont.load_default(size=size)


def compose():
    names = json.loads((ROOT/'Art/Locked/approved.json').read_text())
    out = Image.new('RGB', (1312, 1430), '#020712')
    pen = ImageDraw.Draw(out)

    def text(x, y, label, tint=STEEL, font='consola', size=15):
        pen.text((x, y), label, font=face(font, size), fill=tint, anchor='lm')

    def rule(y):
        pen.line((36, y, 1276, y), '#294151')

    def stamp(img, x, y, bg):
        tile = Image.new('RGBA', img.size, bg)
        tile.alpha_composite(img)
        out.paste(tile, (x, y))

    text(36, 46, 'Solar Cutthroats', CREAM, 'georgia', 36)
    text(369, 50, 'SC   /   3000     +     EARTH ORBIT', GOLD)
    text(969, 50, 'HULL REGISTER    /    PLATES 01–08', GOLD)
    rule(88)
    text(36, 112, '01   /   BROADSIDE', GOLD)
    text(444, 112, '02   /   OBLIQUE', GOLD)
    text(866, 112, 'SELECTION PROOFS    ·    PIXELS AT 1:1', GOLD)
    for j, key in enumerate(IDS):
        top = 136+j*312
        tone = TONE[j]
        text(866, top+27, key, tone, 'consolab', 21)
        text(910, top+26, names[key]['name'], CREAM, 'georgia', 23)
        text(866, top+67, 'FLIGHT    61×44       112×73', STEEL, size=13)
        text(1144, top+67, 'UNITY    98×71', STEEL, size=13)
        for i, view in enumerate(VIEWS):
            img = pic(key, view)
            stamp(img, 36+408*i, top, '#071421')
            for k, x in ((0, 866), (1, 963), (3, 1144)):
                w, h = SLOTS[k]
                y = top+124+92*i-h//2
                pen.rectangle((x-1, y-1, x+w, y+h), outline=tone if i == 0 else '#365366')
                stamp(slot(img, (w, h)), x, y, '#061322' if k != 3 else '#02050b')
        rule(top+298)
    text(36, 1401, 'SHIPYARD  +  HERALDRY     /     CPU ENGRAVINGS', GOLD, size=13)
    text(866, 1401, '392 × 284    ·    TRANSPARENT    ·    sRGB', STEEL, size=13)
    HERE.mkdir(parents=True, exist_ok=True)
    out.save(HERE/'contact.jpg', quality=96, subsampling=0, optimize=True)
    print(HERE/'contact.jpg')


if __name__ == '__main__':
    compose()
