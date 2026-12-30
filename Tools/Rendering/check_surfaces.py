"""Check the PNG triplets, globe maps and Radiance panorama without importing assets in Unity."""
from math import ceil
from pathlib import Path
import re
import sys

from PIL import Image, ImageChops

FOLDER = Path(__file__).resolve().parents[2] / 'Unity/Assets/Resources/Surface'
SURFACES = ('metal', 'gold', 'wood', 'cloth', 'glass', 'rock')
CLOUD_CUTOUT = 0.42


def cloud_coverage(image):
    if image.mode != 'RGBA':
        raise ValueError('Clouds.png: expected straight RGBA with alpha')
    alpha = image.getchannel('A').histogram()
    visible = sum(alpha[ceil(255 * CLOUD_CUTOUT):])
    if not 0 < visible < sum(alpha):
        raise ValueError(f'Clouds.png: cutout at {CLOUD_CUTOUT} hides the entire Earth or every cloud')
    return visible / sum(alpha)


def inspect_planets(folder):
    maps = {}
    for name in ('Earth', 'Night', 'Moon', 'Clouds'):
        with Image.open(folder / f'{name}.png') as image:
            image.load()  # Read every row, not just the PNG header.
            if image.format != 'PNG' or image.width != 2 * image.height:
                raise ValueError(f'{name}.png: expected a 2:1 equirectangular PNG')
            if name == 'Clouds':
                coverage = cloud_coverage(image)
            elif image.mode != 'RGB' or not image.getbbox():
                raise ValueError(f'{name}.png: expected a non-empty RGB map')
            maps[name] = image.size
    if maps['Earth'] != maps['Night']:
        raise ValueError('Night.png: resolution differs from Earth.png')
    return maps, coverage


def mask_range(mask, key):
    if mask.mode != 'RGBA':
        raise ValueError(f'{key}_M.png: expected RGBA including smoothness')
    low, high = mask.getchannel('A').getextrema()
    if low == high:
        raise ValueError(f'{key}_M.png: constant smoothness; check alpha export')
    return low, high


def inspect_maps(folder):
    results = {}
    for key in SURFACES:
        with (Image.open(folder / f'{key}.png') as tint,
              Image.open(folder / f'{key}_N.png') as normal,
              Image.open(folder / f'{key}_M.png') as mask):
            if tint.size != normal.size or tint.size != mask.size:
                raise ValueError(f'{key}: mismatched map dimensions')
            r, g, b = tint.convert('RGB').split()
            if ImageChops.difference(r, g).getbbox() or ImageChops.difference(g, b).getbbox():
                raise ValueError(f'{key}.png: expected grayscale modulation, not a baked tint')
            if normal.mode not in ('RGB', 'RGBA') or normal.getchannel('B').getextrema()[0] < 127:
                raise ValueError(f'{key}_N.png: expected a positive-Z tangent normal')
            low, high = mask_range(mask, key)
            results[key] = dict(size=tint.size, min_alpha=low, max_alpha=high)
    return results


def inspect_sky(stream):
    """Walk all four channels of every scanline in a modern RGBE panorama, including RLE runs."""
    if stream.readline().strip() != b'#?RADIANCE':
        raise ValueError('Sky.hdr: not a Radiance file')
    headers = []
    while line := stream.readline().strip():
        headers.append(line)
    if b'FORMAT=32-bit_rle_rgbe' not in headers:
        raise ValueError('Sky.hdr: expected Radiance RGBE encoding')
    resolution = re.fullmatch(rb'-Y (\d+) \+X (\d+)', stream.readline().strip())
    if not resolution:
        raise ValueError('Sky.hdr: missing -Y +X orientation')
    height, width = map(int, resolution.groups())
    if width != 2 * height or not 8 <= width <= 32767:
        raise ValueError('Sky.hdr: expected 2:1 lat-long panorama')

    def take(n):
        packet = stream.read(n)
        if len(packet) != n:
            raise ValueError('Sky.hdr: truncated RGBE data')
        return packet

    prefix = b'\x02\x02' + width.to_bytes(2, 'big')
    peak_exponent = 0
    for row in range(height):
        if take(4) != prefix:
            raise ValueError(f'Sky.hdr: invalid scanline {row}')
        for channel in range(4):
            remaining = width
            while remaining:
                count = take(1)[0]
                length = count if count <= 128 else count - 128
                if not 0 < length <= remaining:
                    raise ValueError(f'Sky.hdr: invalid run length on line {row}')
                values = take(length if count <= 128 else 1)
                if channel == 3:
                    peak_exponent = max(peak_exponent, max(values))
                remaining -= length
    if peak_exponent <= 128:
        raise ValueError('Sky.hdr: no HDR highlights; check sky exposure')
    return width, height, peak_exponent - 128


def main():
    planets, coverage = inspect_planets(FOLDER)
    print(f'OK {planets}; {coverage:.2%} cloud coverage at alpha {CLOUD_CUTOUT}')
    for key, info in inspect_maps(FOLDER).items():
        print(f"OK {key}: {info['size']} grayscale, tangent normal, RGBA; alpha {info['min_alpha']}..{info['max_alpha']}")
    with (FOLDER / 'Sky.hdr').open('rb') as stream:
        width, height, exponent = inspect_sky(stream)
    print(f'OK Sky.hdr: {width}x{height}, RGBE scanlines complete, max exponent {exponent}')


if __name__ == '__main__':
    try:
        main()
    except (OSError, ValueError) as error:
        sys.exit(f'FAILED: {error}')
