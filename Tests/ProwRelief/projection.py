"""Run the project's actual shipping LOD coverage tests, narrowed to paired Ghost."""
import json, sys, subprocess
from bench import emit, fresh, invoke, sha
from survey import BASE


def run(target):
    out=target/'Tests/ShipLOD';out.mkdir(parents=True,exist_ok=True)
    proof=(BASE/'Tests/ShipLOD/proof.py').read_bytes()
    test=(BASE/'Tests/ShipLOD/test_fleet.py').read_bytes()
    for k,b in [('proof.py',proof),('test_fleet.py',test)]:
        if (out/k).exists():assert (out/k).read_bytes()==b
        else:emit(out/k,b)
    assert not (target/'Art/ShipLOD/metrics.json').exists()
    assert not (target/'Art/ShipLOD/24_comparison-private.png').exists()
    # The full-fleet report uses hull 02 as the dictionary key template.
    # Choose 24 here; keep the actual raster and tests as they are.
    narrowed=proof.replace(b"table['02']",b"table['24']").replace(b"'_comparison.png'",b"'_comparison-private.png'")
    emit(out/'single.py',narrowed)
    # Set just the design set under observation; the proof model, reduction,
    # projections, geometry, data and test conditions are unchanged.
    code="import sys,runpy;sys.path.insert(0,'Art/Shipyard');import forge;forge.NAMES={24:forge.NAMES[24]};sys.path.insert(0,'Tests/ShipLOD');"
    invoke(target,sys.executable,'-B','-c',code+"runpy.run_path('Tests/ShipLOD/single.py',run_name='__main__')")
    result=subprocess.run([sys.executable,'-B','-c',code+"import unittest;unittest.main('test_fleet',verbosity=2)"],cwd=target,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    emit(out/'result.txt',result.stdout);print(result.stdout.decode());result.check_returncode()
    emit(out/'source.json',json.dumps({'proof':sha(proof),'test':sha(test),'design':24},indent=2).encode())
if __name__=='__main__':run(fresh(sys.argv[1]))
