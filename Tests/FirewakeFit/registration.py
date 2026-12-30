"""Register the new Firewake mount against every face of the 04 casting.

Reconstruct from float32 *exported* vertices, not the generator or its source
coordinates. All measurements are in reflected gameplay axes and metres.
"""
from contextlib import contextmanager
from math import cos, radians, sin
from pathlib import Path
import hashlib
import json
import sys
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / 'Fairlead'))
from bench import ARCHIVE, ROOT, TARGET as BENCH, EVIDENCE
from probe import pieces, models, np
from angles import ORIGINAL, BIRD

REFIT = json.loads((HERE/'refit.json').read_bytes())


def archived():
    with zipfile.ZipFile(ARCHIVE) as z:
        data = z.read(BIRD)
    assert hashlib.sha256(data).hexdigest() == ORIGINAL, 'corrupt 04 control'
    return data


@contextmanager
def target():
    choices = set(sys.argv) & {'--before', '--classic', '--bench'}
    if len(choices) > 1 or ('--save' in sys.argv and choices):
        raise SystemExit('Choose one input. Only the live refit can be saved.')
    if '--before' in choices:
        yield ROOT / 'Evidence/FirewakeFit/before.glb'
    elif '--classic' in choices:
        with tempfile.TemporaryDirectory(dir=EVIDENCE) as tmp:
            path = Path(tmp) / '10.glb'
            path.write_bytes(archived())
            yield path
    else:
        yield (BENCH if '--bench' in choices else ROOT) / BIRD


def geometry(path):
    rows = list(models.glb(path))
    return [(name, mat, len(f)) for name, mat, _, f in rows], np.concatenate([p[f] for _, _, p, f in rows])


def classic():
    with zipfile.ZipFile(ARCHIVE) as z:
        path = zipfile.Path(z, BIRD)
        assert hashlib.sha256(path.read_bytes()).hexdigest() == ORIGINAL, 'corrupt 04 control'
        return geometry(path)


def align(p, origin, axis, degrees):
    n = np.array(axis) / np.linalg.norm(axis)
    v = p - origin
    a = radians(degrees)
    return origin + v*cos(a) + np.cross(n, v)*sin(a) + (v@n)[..., None]*n*(1-cos(a))


def clip(v):
    return np.clip(v, 0, 1)


def recut(old):
    groups = pieces(old)
    assert len(groups) == 96, "casting count"
    out=old.copy()
    for i,ids in enumerate(groups):
        tri=old[ids]
        # 28 castings per cheek. Recover the old mould depth before
        # compressing it onto the rail. Re-round the iris independently.
        if i < 56:
            sx,y,z=tri.transpose(2,0,1)
            x=20-z
            h=abs(sx)-(1.922+.382*x-.017*x*x)
            if i%28 in (23,24,25):
                dx=.76*(x+.126)
                x=dx-.126
                y=3.522+1.15*(y-3.522)+dx*.088/.48
            aft=.62+(x+1.49)*4.5/6.54
            d=1.922+.382*aft-.017*aft*aft+.4*h-.062
            d+=.3*clip((aft-2)*.49)-.34*clip(.68*(3-y))*clip(.82*(2.9-x))
            d+=.14*np.clip(1.45-x,0,2.45)*clip(.60*(y-1))
            shear=3.86+.48*(y-3)-.088*x-.18*np.clip(x-1.8,0,3.4)
            z=20-aft+.36*clip((3-y)*.76)*clip((3-x)*.95)+.16*clip((x-3)*.52)
            out[ids]=np.stack((np.sign(sx)*d,shear,z),axis=2)
        # The two sets of cutter fittings turn on their original pins.
        # No adjustment to the blades themselves or to the stern.
        elif i < 64:
            out[ids]=align(tri,[0,3.786,21.729],[0,.136,1],54 if i<60 else -54)
        elif 68<=i<72:
            out[ids]=align(tri,[-.627,2.66,21.167],[-.35,-.083,1],67)
    return out


def compare(original, actual):
    palette, old = original
    current, new = actual
    assert current == palette, 'materials, names or group sizes changed'
    assert old.shape == new.shape == (5292, 3, 3), 'ordered triangle count'
    assert pieces(old) == pieces(new), 'casting membership'
    error = float(np.max(np.linalg.norm(recut(old) - new, axis=2)))
    assert error < 3e-6, f'casting registration error: {error:.9f} m'
    return error


def check(path):
    error = compare(classic(), geometry(path))
    print(f'Casting registration: 96 castings, 5292 triangles; peak residual {error*1e6:.4f} micrometres')
