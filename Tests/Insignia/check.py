"""Offline artifact checks. Run with python -B Tests/Insignia/check.py."""
from pathlib import Path
from struct import unpack_from
from xml.etree import ElementTree as ET

from PIL import Image

HERE = Path(__file__).resolve().parent
ART = HERE.parents[1] / 'Art' / 'Insignia'
SIZES = (16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 80, 96, 128, 256)


def check_svg(stem):
    source = ART / f'{stem}.svg'
    assert source.is_file(), f'Missing editable vector: {source}'
    root = ET.parse(source).getroot()
    assert root.attrib['viewBox'].split()[:2] == ['0', '0']
    ids = set()
    for element in root.iter():
        assert element.tag.split('}')[-1] not in ('image', 'text', 'script', 'foreignObject')
        if 'id' in element.attrib:
            name = element.attrib['id']
            assert name not in ids, f'Duplicate #{name} in {source}'
            ids.add(name)
        for attr, value in element.attrib.items():
            if attr.endswith('href'):
                assert value.startswith('#'), f'External resource in {source}'
    for element in root.iter():
        for attr, value in element.attrib.items():
            if attr.endswith('href'):
                assert value[1:] in ids, value
            elif value.startswith('url('):
                assert value.startswith('url(#') and value[5:-1] in ids, value


def check_png(stem, n):
    path = ART / 'png' / f'{stem}-{n}.png'
    with Image.open(path) as im:
        assert im.format == 'PNG' and im.mode == 'RGBA' and im.size == (n, n), path
        alpha = im.getchannel('A')
        counts = alpha.histogram()
        assert counts[0] and counts[255] and sum(counts[1:-1]), path
        for x in (0, n-1):
            for y in (0, n-1):
                assert im.getpixel((x, y)) == (0, 0, 0, 0), path
        if n >= 64:
            x1, y1, x2, y2 = alpha.getbbox()
            assert min(x1, y1, n-x2, n-y2) >= 1, f'Clipped: {path}'
        coverage = sum(i * c for i, c in enumerate(counts)) / (255 * n * n)
        if stem == 'framed':
            assert .65 < coverage < .86, (path, coverage)
        else:
            assert .21 < coverage < .62, (path, coverage)
        if n <= 40:
            # Tiny cuts must retain a bright blade, luminous jib, and warm sail.
            pixels = [(r, g, b) for r, g, b, a in im.get_flattened_data() if a > 220]
            assert sum(r > 224 and g > 238 and b > 213 for r, g, b in pixels) >= 2, f'Lost steel: {path}'
            assert sum(r < 120 and g > 229 and b > 202 for r, g, b in pixels) >= 2, f'Lost cyan: {path}'
            assert sum(r > 234 and g > 156 and b < 130 for r, g, b in pixels) >= 4, f'Lost gold: {path}'
        return coverage


def check_ico(stem, filename):
    path = ART / filename
    assert path.is_file(), f'Missing Windows icon: {path}'
    raw = path.read_bytes()
    assert unpack_from('<HHH', raw) == (0, 1, len(SIZES))
    offset = 6 + len(SIZES) * 16
    with Image.open(path) as icon:
        assert icon.format == 'ICO' and icon.ico.sizes() == {(n, n) for n in SIZES}
        for i, n in enumerate(SIZES):
            entry = unpack_from('<BBBBHHII', raw, 6+i*16)
            assert entry[:6] == (n % 256, n % 256, 0, 0, 1, 32) and entry[7] == offset, entry
            data = raw[offset:offset+entry[6]]
            offset += entry[6]
            reference = ART / 'png' / f'{stem}-{n}.png'
            with Image.open(reference) as png:
                assert icon.ico.getimage((n, n)).convert('RGBA').tobytes() == png.tobytes(), (path, n)
                if n == 256:
                    assert data == reference.read_bytes(), path
                    continue
                assert unpack_from('<IiiHHI', data) == (40, n, n*2, 1, 32, 0), entry
                mask = data[40+4*n*n:]
                stride = (n+31)//32*4
                assert len(mask) == stride*n
                for y in range(n):
                    for x in range(n):
                        bit = mask[(n-y-1)*stride+x//8] & (0x80 >> (x % 8))
                        assert bool(bit) == (png.getpixel((x, y))[3] == 0), (n, x, y)
    assert offset == len(raw), path
    print(f'{filename}: {len(SIZES)} pixel-identical frames, alpha and AND masks OK')


def check_proof():
    proof = HERE / 'proof.png'
    assert proof.is_file(), f'Missing native-size proof: {proof}'
    samples = [('emblem', 512, 325, 345, '#060f1d'), ('framed', 512, 975, 345, '#060f1d')]
    x = 32
    for n in SIZES:
        cell = max(28, n) + 18
        samples.append(('framed', n, x + cell//2, 814, '#101f30'))
        samples.append(('emblem', n, x + cell//2, 1130, '#e4edf0'))
        x += cell
    for x, n in zip((373, 431, 489, 547), (16, 20, 24, 32)):
        samples.extend([('glyph', n, x, 1358, '#060f1d'), ('glyph', n, x+650, 1358, '#e4edf0')])
    with Image.open(proof) as sheet:
        for stem, n, x, y, bg in samples:
            xy = (x-n//2, y-n//2, x+n//2, y+n//2)
            with Image.open(ART / 'png' / f'{stem}-{n}.png') as logo:
                sample = Image.new('RGBA', logo.size, bg)
                sample.alpha_composite(logo)
                assert sheet.crop(xy).convert('RGB').tobytes() == sample.convert('RGB').tobytes(), (stem, n, xy)
    print(f'proof.png: {len(samples)} native crops verified against source pixels')


if __name__ == '__main__':
    for variant in ('emblem', 'framed', 'glyph', 'src/taskbar', 'src/deck', 'src/astrolabe', 'src/rim'):
        check_svg(variant)
    for stem in ('emblem', 'framed', 'glyph'):
        sizes = SIZES + (512, 1024, 2048) if stem != 'glyph' else (16, 20, 24, 32)
        coverage = [check_png(stem, n) for n in sizes]
        print(f'{stem}: {len(sizes)} PNGs; alpha coverage {min(coverage):.1%}–{max(coverage):.1%}')
    check_ico('framed', 'SolarCutthroats.ico')
    check_ico('emblem', 'SolarCutthroats-transparent.ico')
    check_proof()
