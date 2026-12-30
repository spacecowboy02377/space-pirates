"""Paired WebGL framebuffers. Compare on/off at identical camera and simulation time."""
import json
from pathlib import Path
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Evidence/InterceptField'
report = json.loads((OUT / 'frames.json').read_bytes())
frames = report['frames']


def pixels(file):
    return np.asarray(Image.open(file).convert('RGB'), dtype=np.int16)


measures = {}
for key in ('grace', 'deploy', 'armed', 'contact', 'flecks', 'detail', 'lookout', 'battery', 'cooldown'):
    live = pixels(OUT / (key+'.png'))
    control = pixels(HERE / 'obj' / ('base-'+key+'.png'))
    assert live.shape == control.shape == (810, 1440, 3)
    frame, base = frames[key], frames['base-'+key]
    assert (frame['view'], frame['phase']) == (base['view'], base['phase'])
    assert frame['error'] == base['error'] == 0
    assert frame['calls']-base['calls'] == int(frame['count'] > 0 and base['count'] == 0)
    changed = (abs(live-control).max(axis=2) > 22)
    y, x = np.where(changed)
    r, g, b = live.transpose(2, 0, 1)
    stats = measures[key] = dict(
        pixels=len(x),
        box=[int(x.min()), int(y.min()), int(x.max()), int(y.max())] if len(x) else [],
        teal=int((changed & (g > r+32) & (b > r+23) & (g > 122)).sum()),
        brass=int((changed & (r > b+40) & (g > b+18) & (r > 150)).sum()),
        blue=int((changed & (b > g+20) & (b > r+35)).sum()),
        sight=int(changed[363:447, 678:762].sum()))
    print(key, stats)
    if key == 'cooldown':
        assert np.array_equal(control, live), 'residual geometry or light after expiry'
    elif key in ('battery', 'lookout'):
        assert stats['sight'] == 0 and stats['pixels'] > 120, f'{key} needs a clear reticle and a visible hit'
    elif key == 'grace':
        assert stats['blue'] > 200 and stats['brass'] < 20, 'blue only, not a flare'
    else:
        assert stats['teal'] > 130 and stats['brass'] > 140, 'field needs both inks'
        assert stats['pixels'] < .035 * changed.size, 'effect overwhelms view'
assert measures['deploy']['pixels'] > measures['armed']['pixels'] + 350, 'no front on deployment'
assert measures['armed']['pixels'] > 4 * measures['grace']['pixels']
first, late = measures['contact']['box'], measures['flecks']['box']
assert late[2]-late[0] > first[2]-first[0] and late[3]-late[1] > first[3]-first[1], 'no expanding spray'
assert late[0]+late[2] < first[0]+first[2], 'expected outward travel away from the hull'
assert frames['idle']['count'] == frames['cooldown']['count'] == 0
for name in ('02-helm', '05-helm', '10-helm', '24-lean'):
    assert frames[name]['count'] and not frames[name]['error']
(OUT / 'pixels.json').write_text(json.dumps(measures, indent=2)+'\n', encoding='utf-8')
print('Paired WebGL checks: distinct grace, deploy, armed, deflection and cooldown; clear weapon sights.')
