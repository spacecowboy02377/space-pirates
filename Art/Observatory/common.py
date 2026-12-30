"""Shared image utilities. The project root is always relative to this script."""
import hashlib
from pathlib import Path
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Unity' / 'Assets' / 'Resources' / 'Surface'
W, H = 4096, 2048
N = 1024
F = np.float32
TAU = np.float32(2 * np.pi)
KEYS = ('metal', 'gold', 'wood', 'cloth', 'glass', 'rock')


def digest(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def publish(tmp, name):
    # Don't expose partially written assets to the editor or touch identical files.
    OUT.mkdir(parents=True, exist_ok=True)
    p = OUT / name
    if p.exists() and digest(tmp) == digest(p):
        tmp.unlink()
        print('Identical:', name, flush=True)
    else:
        tmp.replace(p)
        print('Wrote:', name, flush=True)


def pixels(x):
    return np.clip(np.rint(x), 0, 255).astype('uint8')


def save_png(name, array):
    tmp = HERE / (name + '.building')
    Image.fromarray(pixels(array)).save(tmp, format='PNG', compress_level=6)
    publish(tmp, name + '.png')


def sat(x):
    return np.clip(x, 0, 1)


def ease(lo, hi, x):
    y = sat((x - lo) / (hi - lo))
    return y*y*(3. - 2.*y)


def blur(a, sigma, towards_pole=False):
    """Separable wrapped Gaussian (no imprecise 8-bit intermediate or tile-edge clamping)."""
    b = a.astype(F, copy=False)
    r = int(np.ceil(3 * sigma))
    weights = np.exp(-.5 * (np.arange(-r, r + 1, dtype=F) / sigma) ** 2)
    weights /= weights.sum()
    for axis in (1, 0):
        pad = [(0, 0)] * b.ndim
        pad[axis] = (r, r)
        padded = np.pad(b, pad, mode='reflect' if towards_pole and axis == 0 else 'wrap')
        out = np.zeros_like(b)
        idx = [slice(None)] * b.ndim
        for k, w in enumerate(weights):
            idx[axis] = slice(k, k + b.shape[axis])
            out += w * padded[tuple(idx)]
        b = out
    return b
