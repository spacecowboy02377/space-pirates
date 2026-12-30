"""Build a compact linear studio panorama from Solar's 4K sky and six shaped softboxes."""
import argparse
from pathlib import Path
import sys

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Art/Observatory'))
from checks import decode_sky

PATH = ROOT / 'Art/FittedFleet/Light/Rig.hdr'
W, H = 1024, 512


def illuminate():
    # Clamp the game sun before filtering as in Flight. The warm studio key replaces the disc.
    sky = decode_sky()
    sky = np.minimum(sky, 8).reshape(H, 4, W, 4, 3).mean(axis=(1, 3))
    y, x = np.mgrid[0:H, 0:W]
    lon, lat = ((x + .5)/H - 1)*np.pi, (.5-(y + .5)/H)*np.pi
    d = np.dstack([np.cos(lat)*np.cos(lon), np.sin(lat), np.cos(lat)*np.sin(lon)])
    energy = 2.35*sky + (.44 + .35*d[:, :, 1:2])*[.133, .19, .33]

    def panel(to, radiance, half_width, half_height, roll=0):
        # Tangent plane shutter with a feathered, slightly inset border.
        axis = np.array(to)/np.linalg.norm(to)
        side = np.cross((0.,1.,0.), axis)
        side /= np.linalg.norm(side)
        up = np.cross(axis, side)
        facing = np.einsum('ijk,k->ij', d, axis)
        a, b = np.cos(roll), np.sin(roll)
        u = np.einsum('ijk,k->ij', d, a*side + b*up) / half_width
        v = np.einsum('ijk,k->ij', d, a*up - b*side) / half_height
        r = np.maximum(abs(u), abs(v)) / np.maximum(.001, facing)
        ramp = np.clip(10 - 10*r, 0, 1)
        light = (ramp*ramp*(3-2*ramp)) * (.91 + .09*np.cos(2.7*r))
        energy[:] += light[:, :, None] * radiance

    panel((.51, .91, .25), (4.4, 3.71, 2.96), .65, .29, .22)
    panel((-.71, .31, -.13), (1.15, 2.68, 4.5), 1.2, .11, -.14)
    panel((.39, .38, -.9), (2.91, 1.77, 1.13), .34, .59, -.48)
    panel((-.13, -.44, 1), (.87, 1.38, 2.1), .47, .25, .28)
    panel((1, -.29, .4), (1.4, .98, .78), .6, .045, .12)
    panel((.48, -.78, -.55), (.45, .71, 1.18), .95, .31, -.12)
    if not (np.isfinite(energy).all() and 0 < energy.min() < 1 < energy.max() < 40):
        raise ValueError('Invalid light energy')
    return energy


def rgbe(pixels):
    exponent = np.frexp(pixels.max(axis=2))[1]
    channels = np.ldexp(pixels, 8-exponent[:, :, None]).astype('u1')
    result = bytearray(f'#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y {H} +X {W}\n'.encode('ascii'))
    # Literal packets, also readable by Three's RGBELoader. Deflated by the offline viewer.
    for row in np.dstack([channels, (128 + exponent).astype('u1')]):
        result.extend((2, 2, W >> 8, W & 255))
        for part in row.T.reshape(-1, 128):
            result.append(128)
            result.extend(part.tobytes())
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    source = illuminate()
    data = rgbe(source)
    if args.check:
        if PATH.read_bytes() != data:
            raise ValueError('Studio sky drift')
    else:
        PATH.parent.mkdir(parents=True, exist_ok=True)
        PATH.write_bytes(data)
    print(PATH, len(data), 'bytes; linear RGB range', source.min(), source.max())
