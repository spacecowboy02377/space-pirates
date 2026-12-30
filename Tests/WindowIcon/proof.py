"""Compare Windows' actual DrawIconEx output on dark and light surfaces with the framed PNGs."""
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
from struct import pack
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFont
from flight import ART, api, destroy, extract, user

GDI = c.WinDLL('gdi32', use_last_error=True)
new_dc = api(GDI, 'CreateCompatibleDC', w.HDC, w.HDC)
free_dc = api(GDI, 'DeleteDC', w.BOOL, w.HDC)
new_bitmap = api(GDI, 'CreateDIBSection', w.HBITMAP, w.HDC, c.c_void_p, w.UINT,
                 c.POINTER(c.c_void_p), w.HANDLE, w.DWORD)
select = api(GDI, 'SelectObject', w.HGDIOBJ, w.HDC, w.HGDIOBJ)
release = api(GDI, 'DeleteObject', w.BOOL, w.HGDIOBJ)
flush = api(GDI, 'GdiFlush', w.BOOL)
draw = api(user, 'DrawIconEx', w.BOOL, w.HDC, c.c_int, c.c_int, w.HICON,
           c.c_int, c.c_int, w.UINT, w.HBRUSH, w.UINT)


def render(exe, n, background):
    # A memory DC with a top-down, 32-bit DIB. No display, game window or shell icon cache.
    header = pack('<IiiHHIIiiII', 40, n, -n, 1, 32, 0, 0, 0, 0, 0, 0)
    bits, icon = c.c_void_p(), w.HICON()
    dc = new_dc(None)
    bitmap = new_bitmap(dc, header, 0, c.byref(bits), None, 0)
    old = select(dc, bitmap)
    try:
        if not bits or not old or extract(str(exe), 0, n, n, c.byref(icon), None, 1, 0) != 1:
            raise c.WinError(c.get_last_error())
        c.memmove(bits, bytes((*background[::-1], 255)) * (n*n), 4*n*n)
        if not draw(dc, 0, 0, icon, n, n, 0, None, 3) or not flush():
            raise c.WinError(c.get_last_error())
        return Image.frombytes('RGB', (n, n), c.string_at(bits, 4*n*n), 'raw', 'BGRX')
    finally:
        if icon:
            destroy(icon)
        select(dc, old)
        release(bitmap)
        free_dc(dc)


def proof(exe):
    with Image.open(ART) as ico:
        sizes = sorted(w for w, h in ico.ico.sizes())
    backgrounds = [(12, 24, 39), (235, 239, 241)]
    width = sum(n + 24 for n in sizes) + 24
    sheet = Image.new('RGB', (width, 640))
    label = ImageDraw.Draw(sheet)
    font = ImageFont.load_default(size=14)
    worst = 0
    for row, bg in enumerate(backgrounds):
        y = 320 * row
        sheet.paste(bg, (0, y, width, y + 320))
        x = 24
        for n in sizes:
            image = render(exe, n, bg)
            with Image.open(ART.parent / 'png' / f'framed-{n}.png') as cut:
                expected = Image.new('RGBA', cut.size, bg)
                expected.alpha_composite(cut)
            delta = max(high for low, high in ImageChops.difference(expected.convert('RGB'), image).getextrema())
            if delta > 2:  # 8-bit premultiplied colour and background each round separately in GDI.
                raise ValueError(f'{n}px on {bg}: channel error {delta}')
            worst = max(worst, delta)
            sheet.paste(image, (x, y + 150 - n//2))
            label.text((x + n//2, y + 292), str(n), anchor='mm', font=font, fill=backgrounds[1-row])
            x += n + 24
    path = ART.parents[2] / 'Evidence/WindowIcon/Windows.png'
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(path)
    print(f'{len(sizes) * len(backgrounds)} native Windows renders match PNG composites within {worst}/255: {path}')


if __name__ == '__main__':
    proof(Path(sys.argv[1]).resolve(strict=True))
