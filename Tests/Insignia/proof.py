"""Compose native-size portfolio and Windows resource proof; no resizing."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ART = HERE.parents[1] / 'Art' / 'Insignia'
DARK = '#060f1d'
LIGHT = '#e4edf0'
GILT = '#ffda90'
AQUA = '#75eee5'


def proof():
    page = Image.new('RGBA', (1300, 1416), DARK)
    draw = ImageDraw.Draw(page)

    def label(x, y, text, size, colour, anchor='lm'):
        draw.text((x, y), text, anchor=anchor, fill=colour, font=ImageFont.load_default(size))

    def center(im, x, y):
        page.alpha_composite(im, (x-im.width//2, y-im.height//2))

    def raster(stem, size, x, y):
        with Image.open(ART / 'png' / f'{stem}-{size}.png') as image:
            center(image, x, y)

    label(38, 41, 'SOLAR CUTTHROATS', 28, GILT)
    label(347, 41, '/    THE LAST TACK', 19, '#e2eff3')
    label(1262, 41, 'APPLICATION ART    /    NATIVE PIXELS    /    VIEW AT 100%', 15, AQUA, 'rm')
    draw.line((38, 72, 1262, 72), fill='#32516a')
    draw.line((650, 98, 650, 602), fill='#15334c')
    for x, stem, caption in [(325, 'emblem', 'OPEN EMBLEM'), (975, 'framed', 'ASTROLABE MOUNT')]:
        raster(stem, 512, x, 345)
        label(x, 628, caption + '    /    512 PX', 16, GILT, 'mm')

    for cy, file, face, ink, accent, title in [
        (814, 'SolarCutthroats.ico', '#101f30', '#d3e6ec', AQUA, 'FRAMED'),
        (1130, 'SolarCutthroats-transparent.ico', LIGHT, '#132b3f', '#1b6f81', 'OPEN'),
    ]:
        draw.rectangle((0, cy-150, 1299, cy+165), fill=face)
        label(40, cy-101, title + '   /   WINDOWS ICO', 18, accent)
        label(40, cy-69, file + '     ·     Embedded frames, decoded at 1:1', 15, ink)
        x = 32
        with Image.open(ART / file) as icon:
            for n, _ in sorted(icon.ico.sizes()):
                width = max(28, n) + 18
                cx = x + width//2
                center(icon.ico.getimage((n, n)), cx, cy)
                label(cx, cy + n//2 + 18, str(n), 13, ink, 'mm')
                x += width
        label(40, cy+116, '16 - 20     MASTHEAD       /       24 - 40     TASKBAR       /       48 - 96     DECK       /       128 - 256     MASTER', 13, accent)

    draw.rectangle((650, 1296, 1299, 1415), fill=LIGHT)
    draw.line((650, 1296, 1299, 1296), fill='#aebfc7')
    for dx, ink in [(0, AQUA), (650, '#174858')]:
        label(40+dx, 1344, 'MASTHEAD GLYPH', 18, ink)
        label(40+dx, 1371, 'Standalone   /   Unframed', 14, ink)
        for i, n in enumerate((16, 20, 24, 32)):
            x = dx + 373 + 58*i
            raster('glyph', n, x, 1358)
            label(x, 1391, str(n), 13, ink, 'mm')
    page.convert('RGB').save(HERE / 'proof.png', compress_level=9)


if __name__ == '__main__':
    proof()
