"""Use the actual CrestSafety sight, walking, repair, scorch and port envelopes.

Keep only the two reader functions required by fit.py from models.py, so no
assumption about the separate Heraldry catalogue can enter this Shipyard test.
"""
from collections import Counter
import json, sys, zipfile
from check import added, fresh, emit, OUT, INPUT, sha
from contact import rows
from survey import BASE, DEV, PLAY, FLIGHT

ENV=OUT/'fitInputs'

def freeze():
    ENV.mkdir();log={}
    with zipfile.ZipFile(DEV) as dev,zipfile.ZipFile(PLAY) as f:
        for key in ('Art/Harbor/Web/Captain.glb','Unity/Assets/Resources/Harbor/Captain.bytes'):
            blob=dev.read(key);emit(ENV/key,blob);log[key]=sha(blob)
        assert log['Art/Harbor/Web/Captain.glb']==sha(f.read(FLIGHT+'hull/Captain.glb'))
        robot=f.read(FLIGHT+'hull/robot.json');emit(ENV/'Art/Fitout/robot.json',robot);log[FLIGHT+'hull/robot.json']=sha(robot)
    for file in ('models.py','damage.py','fit.py'):
        src='Tests/CrestSafety/'+file;body=(BASE/src).read_bytes();log[src]=sha(body)
        if file=='models.py':
            text=body.decode();body=(text[:text.index('EVIDENCE =')]+ 'from geometry import require\nimport export as anchors\n\n'+text[text.index('def glb('):text.index('def seat(')]).encode()
        emit(ENV/src,body)
    emit(ENV/'inputs.json',json.dumps(log,indent=2).encode())
    print(log)


def run(target):
    sys.path.insert(0,str(ENV/'Tests/CrestSafety'))
    from fit import check_axes, check_deck, check_sights
    from damage import damage, scorch
    stock,kit,parts,_=added(target);kit.lower=kit.lo.min(1);kit.upper=kit.hi.max(1)
    model=json.loads((INPUT/'Art/Anchors/fleet.json').read_bytes())['24']
    records=list(rows('ordinary'));walked=[r['point'] for r in records if r['label']=='deck']
    shots=[r for r in records if r['label'] not in ('deck','refused','scan')];scan=[r for r in records if r['label']=='scan']
    fail=('geometry_errors','sight_errors','repair_errors','cloth_errors','tear_misses','deck_contacts','scanner_contacts','scar_envelopes')
    extra=('sights_behind_base','scope_overlays','repair_envelopes','panels','raking_scars')
    data={k:[] for k in (*fail,*extra)}
    check_axes('24',model,parts,kit,data);check_deck(model,stock,kit,walked,data);check_sights('24',kit,stock,shots,data)
    damage(shots,model,parts,kit,data,scan)
    grid={'raking_scars':[]}
    for r in rows('held'):
        if r['hit']:scorch(r,kit,grid)
    data['held_scar_bound']=dict(Counter(r['client'] for r in grid['raking_scars']))
    print({k:len(v) if isinstance(v,list) else v if k!='repairs' else list(v) for k,v in data.items()})
    if '--record' in sys.argv:emit(target/'fit.json',json.dumps(data,indent=2).encode())
    assert not any(data[k] for k in fail),[k for k in fail if data[k]]
    assert not data['held_scar_bound'] and not data['scope_overlays'] and not data['raking_scars']
if __name__=='__main__':
    if sys.argv[1]=='--freeze':freeze()
    else:run(fresh(sys.argv[1]))
