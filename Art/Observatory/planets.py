"""Prepare four registered north-up maps. The local NASA archive is sufficient to rebuild."""
import json
from contextlib import contextmanager
from urllib.request import urlopen, Request
from urllib.error import URLError
from shutil import copyfileobj
from PIL import Image
import numpy as np
from common import HERE, W, H, F, digest, save_png, blur, ease, sat


def sources():
    manifest = json.loads((HERE / 'inputs.json').read_text(encoding='utf8'))
    paths = {}
    for key, info in manifest.items():
        p = HERE / 'sources' / info['file']
        if not p.is_file():
            fetch(p, info)
        if digest(p) != info['sha256']:
            raise ValueError('Source checksum mismatch; inspect before any replacement: ' + str(p))
        paths[key] = p
    return paths


def fetch(p, info):
    p.parent.mkdir(exist_ok=True)
    part = p.with_suffix('.part')
    for url in info['urls']:
        try:
            with urlopen(Request(url, headers={'User-Agent': 'Observatory/1.0'}), timeout=90) as f:
                with part.open('wb') as out:
                    copyfileobj(f, out, 1024 * 256)
            if digest(part) == info['sha256']:
                part.replace(p)
                return
            print('Checksum mismatch:', url)
        except (URLError, TimeoutError) as e:
            print(url, e)
        finally:
            part.unlink(missing_ok=True)
    raise OSError('Missing original, see inputs.json: ' + p.name)


@contextmanager
def original(path):
    # Only open hash-pinned NASA files at these large sizes. Preserve the full LOLA height precision.
    limit = Image.MAX_IMAGE_PIXELS
    try:
        Image.MAX_IMAGE_PIXELS = 234_000_000
        with Image.open(path) as src:
            yield src
    finally:
        Image.MAX_IMAGE_PIXELS = limit


def raster(path, channel=None):
    with original(path) as src:
        if channel:
            src = src.convert(channel)
        return np.array(src.resize((W, H), Image.Resampling.LANCZOS), dtype=F)


def sphere(a, seam_width=2):
    # Small residual disagreements at the dateline and polar singularity of the source mosaics.
    for i in range(seam_width):
        mix = .34 * (1 - i/seam_width)**2
        delta = (a[:, -1-i] - a[:, i]) * mix
        a[:, i] += delta
        a[:, -1-i] -= delta
    for edge in (a, a[::-1]):
        pole = np.mean(edge[:2], axis=(0, 1))
        for j in range(6):
            edge[j] = pole + (edge[j] - pole) * ease(0, 6, j)
    return a


def fix_ne_corner(m):
    # Both August rasters have a bright triangular fill artefact in open Arctic water.
    # Interpolate across longitude from the adjacent *ocean*, retaining the rest of the coastline.
    for y in range(89):
        width = min(512, int(87/(y + .4)) + 3)
        u = np.linspace(0, 1, width + 2, dtype=F)[1:-1, None]
        m[y, -width:] = (1-u) * m[y, -width-1] + u * m[y, 0]


def earth(paths):
    day = raster(paths['day'])
    shelf = raster(paths['shelf'])
    for m in (day, shelf):
        fix_ne_corner(m)
    r, g, b = day.transpose(2, 0, 1)
    # Blue Marble uses a nearly uniform navy in deep water. A restrained dose of the
    # sister bathymetry map adds shelf contours, without painting a relief atlas on the sea.
    sea = ease(1, 13, b - .55*r - .45*g) * (1 - ease(22, 84, r))
    sea = np.maximum(sea, (1 - ease(5, 16, np.maximum(r, g))) * ease(0, 8, b))
    depth = sat((.66*shelf[:, :, 2] + .34*shelf[:, :, 1] - 13) / 78)
    depth = .52*depth + .48*blur(depth, 1.9, True)
    tropics = np.sin(np.pi * (np.arange(H, dtype=F)[:, None]+.5)/H) ** 1.6
    sea_color = np.stack([7 + 4*depth + r*.29,
                          26 + 9*tropics + 26*depth**1.4 + g*.63,
                          57 + 9*tropics + 28*depth + .68*b], 2)
    # Lift foliage and desaturate near-white snow a little, never add sun, limb or atmospheric shading.
    land = 248 * np.power(day / 255, .85) + np.array([2., 4., 6.], dtype=F)
    gray = day.mean(2)
    fine = gray - blur(gray, .95, True)
    land += (.36 * np.clip(fine, -24, 24))[:, :, None]
    color = land + (sea_color-land)*sea[:, :, None]
    save_png('Earth', sphere(color))
    # Leave room for coastlines and small islands one texel outside the land-colour boundary.
    land = (color[:, :, 0] > 15) | (color[:, :, 1] > 84) | (color[:, :, 2] < 45)
    return ease(.015, .20, blur(land.astype(F), .85, True))


def night(paths, coast):
    # Preserve small, high-radiance targets via a power mean. BOX is positive (no ringing
    # into the black ocean). Keep a tight core and a small, smoothly rolled shoulder.
    with original(paths['lights']) as im:
        levels = np.arange(256, dtype=F) / 255
        lookup = ((levels**1.85)*65535).round().astype('uint16')
        energy = lookup[np.asarray(im.convert('L'))]
        down = np.asarray(Image.fromarray(energy).convert('F').resize((W, H), Image.Resampling.BOX))
    flux = np.maximum((down/65535.)**(1/1.85)-.009, 0)
    intensity = sat(1 - np.exp(-3.35*flux))
    halo = blur(intensity, 1.25, True)
    v = sat(intensity + halo*.205) * coast
    v[v < .009] = 0
    # Dim streets read as amber; concentrated city cores approach warm-white.
    rgb = np.stack([v, v*(.545+.416*v), v*(.215+.575*v**2)], 2)
    save_png('Night', sphere(rgb*255))


def clouds(paths):
    c = raster(paths['cloud'], 'L')/255
    high = c - blur(c, 1.45, True)
    coverage = sat((c + .21*high - .042)/.90)**1.24
    coverage = sphere(coverage, 5)
    # Straight alpha, *not* RGB multiplied by coverage. Even zero-alpha pixels retain bright RGB.
    ice = 242.0 + 11*coverage + np.clip(high*20., -9, 4)
    save_png('Clouds', np.stack([ice-2., ice, ice+3, 255*coverage], 2))


def moon(paths):
    rgb = raster(paths['moon'])
    km = (raster(paths['relief'], 'F') - 20000) * .0005
    # Isotropic local convexity: keep crater rims legible even on a plain sphere. No fixed light vector.
    relief = .75*(km-blur(km, 1.12, True)) + .25*(km-blur(km, 3.7, True))
    lum = rgb.mean(2)
    grain = lum - blur(lum, .93, True)
    color = (rgb-183)*1.08 + 162 + (.18*grain + 16*np.tanh(2.6*relief))[:, :, None]
    save_png('Moon', sphere(color))


def build():
    paths = sources()
    land = earth(paths)
    night(paths, land)
    clouds(paths)
    moon(paths)


if __name__ == '__main__':
    build()
