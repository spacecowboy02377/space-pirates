"""Check near transport and the existing stern casting without changing its original hash pin."""
import json, sys, subprocess, zipfile
from bench import emit, fresh, sha, INPUT, NEAR
from survey import BASE, DEV
from check import geo, added, np

def verify(target):
    out=target/'contracts';out.mkdir()
    for name in ['Art/Shipyard/test_delivery.py','Art/Heraldry/24/test_fit.py','Art/Locked/approved.json']:
        emit(target/name,(BASE/name).read_bytes())
    emit(target/'Art/Anchors/fleet.json',(INPUT/'Art/Anchors/fleet.json').read_bytes())
    with zipfile.ZipFile(DEV) as z:
        k='Art/Heraldry/24/24.glb';raw=z.read(k);assert raw==(BASE/k).read_bytes();emit(target/k,raw)
    checks={'near':"import sys; sys.path.insert(0,'Art/Shipyard'); import forge,unittest;forge.NAMES={24:forge.NAMES[24]};unittest.main('test_delivery',verbosity=2)",
            'stern':"import sys;sys.path.insert(0,'Art/Heraldry/24');import unittest;unittest.main('test_fit',argv=['fit','Ghost.test_accessory','Ghost.test_gallery_fit','Ghost.test_closed_castings'],verbosity=2)"}
    for name,code in checks.items():
        r=subprocess.run([sys.executable,'-B','-c',code],cwd=target,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
        emit(out/(name+'.txt'),r.stdout);print(r.stdout.decode());r.check_returncode()
    old=sha((INPUT/NEAR[0]).read_bytes());new=sha((target/NEAR[0]).read_bytes())
    assert old!=new and old in (target/'Art/Heraldry/24/test_fit.py').read_text(encoding='utf-8')
    _,kit,parts,delta=added(target);b=geo.load('24');unchanged=[]
    for name,m in parts.items():
        assert np.array_equal(m.p.min(0),b[name].p.min(0)) and np.array_equal(m.p.max(0),b[name].p.max(0))
        if name not in delta:unchanged.append(name)
    res=dict(existing_pin=old,candidate_sha=new,old_pin_is_not_a_candidate_check=True,mesh_bounds_preserved=len(parts),untouched=unchanged)
    emit(out/'preserved.json',json.dumps(res,indent=2).encode());print(len(parts),'bounds;',len(unchanged),'untouched. Legacy pin belongs to 04.4.')
if __name__=='__main__':verify(fresh(sys.argv[1]))
