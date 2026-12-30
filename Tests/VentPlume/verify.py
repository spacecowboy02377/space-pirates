"""Read-only checks of the published measurements, independent of the render scratch."""
import gzip, json, sys
from study import EV, HERE, ROOT, PATCH, PAIR, WORK, sha, digest, run

paths={p.relative_to(EV).as_posix():p for p in EV.rglob('*') if p.is_file() and p.name!='SHA256SUMS'}
hashes={}
for line in (EV/'SHA256SUMS').read_text().splitlines():
    h,n=line.split('  ');assert n not in hashes;hashes[n]=h
assert set(paths)==set(hashes) and all(sha(p)==hashes[n] for n,p in paths.items())
def data(n):return json.loads((EV/'data'/n).read_text(encoding='utf8'))
d=data('webgl.json');meta=data('results.json');source=data('sources.json');geom=data('geometry.json')
assert sha(PATCH)==meta['patch'] and set(meta['targets'])==set(PAIR)
assert all(sha(HERE/n)==h for n,h in meta['tools'].items())
assert all(sha(ROOT/n)==source['sources'][n]==meta['targets'][n]['stock'] for n in PAIR)
assert all(sha(ROOT/n)==h for n,h in source['archives'].items())
run('git','apply','--no-index','--check',PATCH,cwd=ROOT)
raw=gzip.decompress((EV/'data/tape.jsonl.gz').read_bytes());assert digest(raw)==d['inputs']['tape']
tape=list(map(json.loads,raw.splitlines()));assert len(tape)==geom['poses']==23
assert geom['xyzError']<.001 and geom['uvError']==0 and geom['nearComparisons']==480
assert not d['errors'] and len(d['samples'])==26 and d['inputs']['art']==source['art']
assert all(x['changed'][0]['clear']==0 for x in d['samples'])
assert len(meta['motion'])==32 and all(x['range']['clear']<x['trial']['clear'] for x in meta['motion'])
assert len(d['perf'])==16
for k,t in d['perf'].items():
    a,b=t['work'];near='mixed' in k
    assert len(t['gpuMs'])+t['disjoint']==(24 if t['block']==8 else 40)
    assert b['draws']-a['draws']==(0 if near or t['aa'] else 1)
    assert b['tris']-a['tris']==(0 if t['aa'] else 240 if near else 24)
sweep=data('ranges.json');assert len(sweep['ranges'])==16 and not sweep['errors']
assert all(u['aa']['clear']==0 for u in sweep['ranges'])
if 'data/compat.json' in hashes:
    live=data('compat.json');assert live['verification']=={'patch':sha(PATCH),'shotWins':14,'artMatchesRelease':True}
    assert not live['errors'] and live['lifecycle']['swaps']>=16
    assert all(u['changed'][0]['clear']==0 for u in live['samples'])
    assert all(live['snapshot'][n]==source['sources'][n] for n in PAIR)
    print('Integration snapshot:',len(live['snapshot']),'sources;',len(live['samples']),'WebGL comparisons')
if '--clean' in sys.argv:assert not WORK.exists() and not (HERE/'__pycache__').exists()
print('PASS:',len(hashes),'artifacts;',sum(p.stat().st_size for p in paths.values()),'bytes; archive and patch hashes, live --check, tape, ground truth, draw budgets and timers')
