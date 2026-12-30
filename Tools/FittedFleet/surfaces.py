"""Repack the actual finish library for glTF and engrave the small castings."""
from functools import lru_cache
from io import BytesIO
from pathlib import Path

import numpy as np
from PIL import Image


SURFACE = Path(__file__).resolve().parents[2] / 'Unity/Assets/Resources/Surface'
PBR = 'pbrMetallicRoughness'


def png(samples):
    pixels = Image.fromarray(np.clip(np.rint(samples), 0, 255).astype('u1'))
    out = BytesIO()
    pixels.save(out, format='PNG', compress_level=6)
    return out.getvalue()


def chase():
    """Periodic hand-chasing plate. Two interlaced cords, starbursts, nail dots and polish.

    Top left UV origin. Distances below are in texels, one 512 square to a half metre.
    Attenuate the incisions on enamel by changing the material's normal scale, not the UVs.
    """
    size = 512
    y, x = np.mgrid[0:size, 0:size] + .5
    tau = np.pi * 2
    phase = tau * x / 128
    v = (y + 32) % 64 - 32
    s, c = np.sin(phase), np.cos(phase)
    # Each crossing passes underneath its partner alternately. A raised lip catches grazing light.
    def score(d, w):
        return np.exp(-(d/w)**2)
    upper, lower = abs(v - 21*s), abs(v + 21*s)
    over = np.where(c >= 0, upper, lower)
    under = np.where(c >= 0, lower, upper)
    cord = np.maximum(score(over - 2.8, 1.1), score(under - 2.8, 1.1) * np.clip(over - 4, 0, 1))
    # In the clear of the braid, punches outline a tiny eight-point rose and a milled rim.
    h = (x % 64) - 32
    r, theta = np.hypot(h, v), np.arctan2(v, h)
    rays = score(r - (7.25 + 2.4*np.cos(4*theta) + 2.1*np.cos(8*theta)), 1.0)
    rose = np.maximum.reduce((rays, score(r-13, 1), score(r-2.5, .9)))
    rim = np.maximum(score(np.abs(v)-29, .95), score(np.hypot((x+4)%8 - 4, 32-abs(v)), 1.25))
    etch = np.maximum.reduce((rim, rose, cord))
    rng = np.random.default_rng(40412)
    polish = rng.standard_normal((size, 1)) * .6 + rng.standard_normal((size, size)) * .35
    wear = np.sin(tau*(x+3*y)/size) + .8*np.sin(tau*(2*x-y)/size) + .35*np.cos(tau*(5*x+7*y)/size)
    lip = sum(np.roll(etch, d, a) for d in (-2, 2) for a in (0, 1)) * .25
    height = -.98*etch + .27*lip + .042*polish + .22*wear
    normal = np.dstack([*(.5 * (np.roll(height, 1, axis) - np.roll(height, -1, axis))
                          for axis in (1, 0)), np.ones_like(x)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    tint = 249 - 34*etch + 8*lip + 1.9*polish + 2.2*wear
    ao = 253 - etch*66 + 1.3*polish
    rough = 227 + 32*etch - 13*lip + 3.7*polish + 5.4*wear
    return {'albedo': png(tint), 'normal': png(127.5 * (1 + normal)),
            'orm': png(np.dstack([ao, rough, np.full_like(ao, 255.)]))}


@lru_cache(None)
def stock(family):
    if family == 'chase':
        return chase()
    with Image.open(SURFACE / f'{family}_N.png') as src:
        n = np.array(src)
    # V was flipped, with explicit tangents, for the Shipyard export. Match Flight's signed scale.
    n[:, :, 1] = 255 - n[:, :, 1]
    with Image.open(SURFACE / f'{family}_M.png') as src:
        mask = np.array(src)
    orm = np.dstack((mask[:, :, 1], 255 - mask[:, :, 3], mask[:, :, 0]))
    out = {'albedo': (SURFACE / f'{family}.png').read_bytes(), 'normal': png(n), 'orm': png(orm)}
    if not (orm[:, :, 2] == 255).all():
        # The player only applies a metalness texture above .2. A glTF ORM affects both channels.
        orm[:, :, 2] = 255
        out['constantMetal'] = png(orm)
    return out


def finish(doc, add_view):
    cache = {}
    sampler = len(doc['samplers'])
    doc['samplers'].append({'wrapS': 10497, 'wrapT': 10497, 'magFilter': 9729, 'minFilter': 9987})

    def texture(family, label):
        name = family + '_' + label
        if name not in cache:
            cache[name] = len(doc['textures'])
            doc['textures'].append({'source': len(doc['images']), 'sampler': sampler})
            doc['images'].append({'name': name, 'mimeType': 'image/png',
                                  'bufferView': add_view(stock(family)[label])})
        return {'index': cache[name]}

    for mat in doc['materials']:
        p = mat[PBR]
        family = mat['extras']['finish']
        extra = family == 'chase'
        if 'baseColorTexture' not in p:
            p['baseColorTexture'] = texture(family, 'albedo')
        if extra:
            strength = .48 if p['metallicFactor'] > .4 else .25
        else:
            strength = .35 if family == 'cloth' else .62
            p['roughnessFactor'] = min(1., max(.4, p['roughnessFactor'] * 1.4))
        mat['normalTexture'] = {**texture(family, 'normal'), 'scale': strength}
        preserve = p['metallicFactor'] <= .2 and 'constantMetal' in stock(family)
        orm = texture(family, 'constantMetal' if preserve else 'orm')
        p['metallicRoughnessTexture'] = orm
        mat['occlusionTexture'] = {**orm, 'strength': .45}
