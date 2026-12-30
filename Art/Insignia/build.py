"""CPU-only vector export. No network, browser, font discovery or temp files."""
import json
from io import BytesIO
from pathlib import Path
from struct import pack

import resvg_py
from PIL import Image, ImageColor

ART = Path(__file__).resolve().parent
PNG = ART / 'png'
ICON_SIZES = (16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 80, 96, 128, 256)
LARGE_SIZES = (512, 1024, 2048)


def render(svg, size):
    scale = 8 if size < 96 else 4 if size < 512 else 2
    src = resvg_py.svg_to_bytes(svg_string=svg, width=size * scale, height=size * scale,
                                skip_system_fonts=True)
    with Image.open(BytesIO(src)) as raster:
        # Pillow resamples RGBA in premultiplied space to avoid dark fringes.
        kernel = Image.Resampling.BOX if size <= 256 else Image.Resampling.LANCZOS
        return raster.convert('RGBA').resize((size, size), kernel)


def read(stem):
    return (ART / f'{stem}.svg').read_text('utf-8')


def frame(src, units):
    bezel = read('src/astrolabe' if units == 512 else 'src/rim')
    artwork = src.split('</desc>', 1)[1].rsplit('</svg>', 1)[0].strip()
    if units < 64:
        artwork = f'<g transform="scale({64 // units})">{artwork}</g>'
    return bezel.replace('<!--ART-->', artwork)


def dib(png):
    # Older shell readers need a bottom-up 32-bit DIB followed by an MSB-first,
    # DWORD-aligned 1-bit transparency mask. The header counts both planes.
    with Image.open(png) as im:
        pixels = im.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    n = pixels.width
    stride = (n + 31) // 32 * 4
    mask = bytearray(n * stride)
    alpha = pixels.getchannel('A')
    for y in range(n):
        for x in range(n):
            if alpha.getpixel((x, y)) == 0:
                mask[y*stride + x//8] |= 0x80 >> (x % 8)
    bits = pixels.tobytes('raw', 'BGRA')
    header = pack('<IiiHHIIiiII', 40, n, n*2, 1, 32, 0, len(bits), 0, 0, 0, 0)
    return header + bits + mask


def write_icon(stem, filename):
    # Pillow's multi-size save can resample one master. Preserve each optical cut.
    directory = bytearray(pack('<HHH', 0, 1, len(ICON_SIZES)))
    start = len(directory) + len(ICON_SIZES) * 16
    payload = bytearray()
    for n in ICON_SIZES:
        png = PNG / f'{stem}-{n}.png'
        data = png.read_bytes() if n == 256 else dib(png)
        directory.extend(pack('<BBBBHHII', n % 256, n % 256, 0, 0, 1, 32,
                              len(data), start + len(payload)))
        payload.extend(data)
    (ART / filename).write_bytes(directory + payload)


def export(svg, stem, n, hints):
    image = render(svg, n)
    # Optical alignment of one-pixel features; never expand the vector silhouette.
    variant = 'emblem' if stem == 'glyph' and n <= 20 else stem
    for ink, pixels in hints.get(f'{variant}-{n}', {}).items():
        rgb = ImageColor.getrgb(hints['palette'][ink])
        for x, y in pixels:
            alpha = image.getpixel((x, y))[3]
            assert alpha >= 200, (variant, n, x, y, alpha)
            image.putpixel((x, y), (*rgb, alpha))
    image.save(PNG / f'{stem}-{n}.png', compress_level=9)


def build():
    PNG.mkdir(exist_ok=True)
    hints = json.loads((ART / 'src' / 'hints.json').read_text('utf-8'))
    cuts = {16: read('glyph'), 32: read('src/taskbar'), 64: read('src/deck'), 512: read('emblem')}
    mounts = {units: frame(svg, units) for units, svg in cuts.items()}
    (ART / 'framed.svg').write_text(mounts[512], encoding='utf-8', newline='\n')
    for stem, sources in [('emblem', cuts), ('framed', mounts)]:
        for n in ICON_SIZES + LARGE_SIZES:
            units = 16 if n <= 20 else 32 if n <= 40 else 64 if n < 128 else 512
            export(sources[units], stem, n, hints)
    for n in (16, 20, 24, 32):
        export(cuts[16], 'glyph', n, hints)
    write_icon('framed', 'SolarCutthroats.ico')
    write_icon('emblem', 'SolarCutthroats-transparent.ico')


if __name__ == '__main__':
    build()
