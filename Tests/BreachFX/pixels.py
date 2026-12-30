"""Check the actual framebuffers, not rendered object counts or source text."""
from pathlib import Path
import sys
import numpy as np
from PIL import Image

DIR = Path(__file__).resolve().parents[2] / 'Evidence' / 'BreachFX'

def frame(name, view):
    with Image.open(DIR / f'{name}-{view}.png') as source:
        assert source.size == (1280, 720)
        return np.array(source.convert('RGB'), dtype=np.int16)

def changed(a, b):
    return int(np.count_nonzero(np.max(np.abs(a - b), axis=2) > 32))

if '--stage' in sys.argv:
    def gauge(state):
        with Image.open(DIR / f'stage-{state}.jpg') as img:
            return np.array(img.convert('RGB'), dtype=np.int16)[330:465,642:720,:]
    # Independent of the closeups: the actual walk camera looks nearly along
    # the wall. A flush plate gives ~200 changed pixels in this shot.
    delta = np.max(np.abs(gauge('inside') - gauge('refilled')), axis=2)
    count = int(np.count_nonzero(delta > 64))
    assert count > 400, ('walk camera pressure gauge', count)
    print(f'Ocean walk camera: {count} pressure recovery pixels')

for view in ['flight', 'managed']:
    # The test wound is beside the cabin bottle rack. A plate hidden by the
    # bottles can render thousands of rim pixels but show no change in pressure.
    recovery = changed(frame('inside', view), frame('refilled', view))
    assert recovery > 4000, (view, 'pressure gauge behind fittings', recovery)
    print(f'{view}: {recovery} pressure recovery pixels')
    if '--rack' in sys.argv:
        continue
    tally = {}
    for name in ['hull-02', 'hull-05', 'hull-10', 'hull-24', 'low-pressure', 'intake', 'deploy', 'weave', 'latch', 'inside', 'refilled', 'scar', 'outside', 'restored', 'lean']:
        tally[name] = changed(frame(name, view), frame(name, 'before'))
        if name == 'restored':
            assert tally[name] == 0, (name, tally)
        else:
            assert tally[name] > 1500, (name, tally)
    assert tally['low-pressure'] < .78 * tally['hull-24'], tally
    assert all(tally['hull-' + k] > 20000 for k in ('02', '05', '10', '24'))
    assert changed(frame('latch', view), frame('inside', view)) > 1500
    print(view, tally)
