"""Probe the isolated WebGL framebuffer captures, not the material constants."""
import json
from math import radians, tan
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
DATA = json.loads((ROOT / 'Art/Anchors/fleet.json').read_bytes())['24']


def frame(label):
    image = Image.open(ROOT / f'Evidence/Wakes/24-{label}.png').convert('RGB')
    return np.asarray(image, dtype=np.int16)


# Straight aft camera and vertical FOV in render.mjs: reflect X in GLTFLoader,
# then camera-right points towards local -X. Sample the actual six slit centres.
rear = frame('transom')
h, w = rear.shape[:2]
for bank in DATA['drives']:
    for slit in bank['slats']:
        x, y, z = slit['center']
        scale = h / (2 * tan(radians(17)) * (33 + z))
        u, v = round(w/2 + x*scale), round(h/2 - (1.72+y)*scale)
        r, g, b = np.median(rear[v-3:v+4, u-3:u+4], axis=(0,1))
        print(f'24: slit ({u}, {v}) RGB {r:g}, {g:g}, {b:g}')
        assert b >= 210 and b-r >= 20 and r-g >= 24, 'expected bright violet, not white or pink'

# Same lens and hull pose: only steering sense and render time differ.
off = frame('trim-off')
bright, pulse = [np.abs(frame(label) - off).max(axis=2) for label in ('trim', 'trim-pulse')]
for delta in (bright, pulse):
    assert np.count_nonzero(delta > 26) > 200, 'no port bow pulse'
    assert np.count_nonzero(delta > 26) < .035*w*h, 'trim too large'
    assert np.count_nonzero(delta[300:550, 540:850] > 26) > 200, 'pulse detached from bow iris'
assert np.count_nonzero(abs(bright-pulse)>26) > 200, 'no frame-to-frame modulation'
print('24: local port bow response to steering reversal and elapsed time OK')
