"""Measure real display pixels and distinct packets. An aperture is not a recognition test."""
from pathlib import Path
import json
import os
import sys
import numpy as np
from PIL import Image

scratch = Path(os.environ['TMPDIR'])
assert 'SalvoSight' in str(scratch) or 'BallisticGlow' in str(scratch)


def read_image(path, box=None):
    with Image.open(path) as image:
        crop = image.crop(box) if box else image
        return np.asarray(crop.convert('RGB'), dtype=np.int16)


def measure(label):
    d = scratch/label
    records = json.loads((d/'records.json').read_text())
    assert not records['errors'] and any(k in records['meta']['renderer'] for k in ('SwiftShader','Direct3D11'))
    stats = []
    for case in records['reports']:
        key, first = case['key'],case['firstSeen']
        off = {s['tick']:s for s in case['shots'] if s['off']}
        on = {s['tick']:s for s in case['shots'] if not s['off']}
        assert off.keys()==on.keys() and len(off)*2==len(case['shots'])
        assert first==min(k for k,s in on.items() if s['flight'])
        for tick,s in on.items():
            assert all(off[tick][field]==s[field] for field in ('frame','x','y','jitter','hud','sight','distance'))
            # Slerp at a camera cut can change the last double-precision bit.
            assert np.allclose(off[tick]['projected'] or [],s['projected'] or [],rtol=0,atol=1e-8)
            assert abs((off[tick]['gateMetres'] or 0)-(s['gateMetres'] or 0))<1e-8
            if tick<first-1:continue
            if not s['flight']:assert tick<first or tick>=case['hit']
            row={k:s[k] for k in ('tick','frame','range','eye','visible','covered','projected','err','gateMetres','flight','vertices','triangles','draws')}
            row.update(key=key,first=first,kind=case['kind'],hit=case['hit'],sight=s['sight'],hud=s['hud'])
            # Every frame has WebGL and WebGL+scope. Check the independent browser
            # composite (including HTML rails and shadows) where screenshots exist.
            for tag in ('raw','view','screen'):
                box=None
                suffix=f'-{tag}'
                if tag=='screen':
                    nearest='nearest' in label and case['hit']-2<=tick<case['hit']
                    if not nearest and tick not in (first,first+3,case['hit']-3):continue
                    suffix=''
                    box=(s['x'],s['y'],s['x']+224,s['y']+146)
                control,live = (read_image(d/f'{key}-{tick}-{arm}{suffix}.png',box) for arm in ('off','on'))
                diff=np.abs(live-control).max(axis=-1)
                if tick==first-1:assert not diff.any(), ('pre-shot difference',key,tick)
                if not s['visible'] or not s['flight']:continue
                x,y,_=s['projected']
                yy,xx=np.ogrid[:diff.shape[0],:diff.shape[1]]
                aperture=(xx+.5+s['x']-x)**2+(yy+.5+s['y']-y)**2<=12**2
                delta=diff[aperture]
                row[tag]={'pixels24':int((delta>=24).sum()),'pixels60':int((delta>=60).sum()),'peak':int(delta.max()),
                          'sum':int(delta.sum()),'total24':int((diff>=24).sum())}
            stats.append(row)
        if 'quick' not in label:assert not on[max(on)]['flight'] and max(on)>=case['hit']
    return records,stats


def floor(records, stats):
    # One or two strong samples on a moving hull can look like a hull glint.
    # Require a small cluster through the first 100 ms; never count the muzzle or hidden shots.
    assert records['meta']['level']==1
    for key in ('long-2','limit-2'):
        rows=[s for s in stats if s['key']==key and 0<=s['tick']-s['first']<3]
        assert len(rows)==3 and all(not s['gateMetres'] and not s['covered'] and s['visible'] for s in rows)
        for s in rows:
            if s['tick']==s['first']:
                for field in ('pixels24','pixels60','sum','peak'):
                    assert s['screen'][field]==s['view'][field],('first-frame HTML overlap',key,field)
            assert s['view']['pixels60']>=4,(key,s['tick'],'fewer than four strong pixels',s['view'])


if __name__=='__main__':
    label=sys.argv[1]
    records,stats=measure(label)
    (scratch/label/'measurements.json').write_text(json.dumps(stats,indent=1))
    for case in records['reports']:
        key=case['key']
        rows=[s for s in stats if s['key']==key and s['flight'] and s['tick']<s['hit']]
        usable=[s for s in rows if s['visible'] and not s['covered'] and not s['gateMetres']]
        start=rows[0]
        print(key,'first',start['view']['pixels24'],start['view']['pixels60'],'clear',len(usable),'/',len(rows),
              'gate',sum(bool(s['gateMetres']) for s in rows),'last clear',usable[-1]['tick'] if usable else '-')
    if '--check' in sys.argv:floor(records,stats)
