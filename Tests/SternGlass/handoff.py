"""Produce the emission-only handoff from the proved private files, never from live edits."""
from pathlib import Path
import difflib,hashlib,json,statistics
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'Evidence/SternGlass';RUN=OUT/'Proof';BASE=OUT/'base'
def load(name):return json.loads((RUN/(name+'.json')).read_bytes())
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
left,right=load('before'),load('after');managed=load('managed');metrics=load('contrast');timing=load('timing')
assert managed['passed'] and not metrics['issues'] and left['completed'] and right['completed']
assert set(metrics['views'])=={id+'-'+angle for id in ('02','05','10','24') for angle in ('launch','low','quarter','reverse','broken')}
assert left['provenance']['assets']==right['provenance']['assets']
assert {name for name,x in left['provenance']['src'].items() if x!=right['provenance']['src'][name]}=={'assets.js'}
assert all(sha(BASE/k)==v for k,v in left['provenance']['src'].items())
assert all(sha(ROOT/'Evidence/Builds/Stage-Release043/Flight'/k)==v for k,v in left['provenance']['assets'].items())
assert all(sha(ROOT/k)==v for k,v in managed['inputs'].items())
assert all(sha(ROOT/'Evidence'/k)==v for k,v in left['provenance']['inputs'].items())
locks=json.loads((ROOT/'Art/Locked/approved.json').read_bytes());n=0
for row in locks.values():
    for filename,hashname in row['files'].items():assert sha(ROOT/'Art/Locked'/filename)==hashname;n+=1
assert n==26
patch=[];sources={};stale=[]
for rel in ('Playtest/src/assets.js','Unity/Assets/Scripts/Art/FleetMesh.cs'):
    filename=Path(rel).name;a=BASE/filename;b=RUN/filename
    for tag,arm,f in [('before',left,a),('after',right,b)]:
        expected=arm['provenance']['src'][filename] if filename=='assets.js' else managed[tag]['source']
        assert sha(f)==expected
    old=a.read_text().splitlines(True);new=b.read_text().splitlines(True)
    chunks=list(difflib.unified_diff(old,new,fromfile='a/'+rel,tofile='b/'+rel,n=3));assert chunks
    # Only additions are allowed. Simulate the hunk in memory using all context lines.
    assert sum(line.startswith('@@ ') for line in chunks)==1 and not any(line.startswith('-') for line in chunks[3:])
    prev=''.join(x[1:] for x in chunks[3:] if x.startswith(' '));after=''.join(x[1:] for x in chunks[3:])
    assert ''.join(old).count(prev)==1 and ''.join(old).replace(prev,after)==''.join(new)
    live=(ROOT/rel).read_text()
    if prev not in live and after not in live:stale.append(rel)
    patch+=chunks;sources[rel]={'base':sha(a),'candidate':sha(b),'addedLines':len(new)-len(old),'deltaBytes':b.stat().st_size-a.stat().st_size}
assert not stale,('Integration context changed; review overlapping work.',stale)
for name,item in metrics['views'].items():
    for tag,arm in [('before',left),('after',right)]:
        for tail in ('','-mask'):
            assert arm['views'][name]['png'+tail]==sha(RUN/f'{name}-{tag}{tail}.png')
    for key in ('budget','pose','camera','lights','exposure','projection','depthDigest','tier','sections'):
        assert left['views'][name][key]==right['views'][name][key]
assert all(left['views'][key]['png']==right['views'][key]['png'] for key in metrics['views'] if key.startswith('24-'))
assert all(len(pairs)==32 and all(p['A']['calls']==p['B']['calls'] and p['A']['triangles']==p['B']['triangles'] for p in pairs) for pairs in timing['sets'].values())
assert timing['settings']==[f['inventory']['10/Stern_window'] for f in (left,right)]
diff=OUT/'stern-glass.diff';diff.write_text(''.join(patch),encoding='utf-8',newline='\n')
receipt=dict(patch=sha(diff),lockedFiles=n,paths=sources,matchedViews=len(metrics['views']),ghostExact=5,managed=managed['comparison'],
             bundleDelta=right['provenance']['bytes']-left['provenance']['bytes'],
             maxSpillByte=max(row['outside7Max'] for row in metrics['views'].values()),
             maxMeanFrameDN=max(row['meanFrameDelta'] for row in metrics['views'].values()),
             low={k:dict(before=row['luma'][0],after=row['luma'][1],medianLift=row['gain'][1],pixels=row['n'],calls=left['views'][k]['budget']['calls'],tris=left['views'][k]['budget']['triangles']) for k,row in metrics['views'].items() if k.endswith('-low')},
             timingMS=load('cost'))
(OUT/'receipt.json').write_text(json.dumps(receipt,indent=2)+'\n')
print('PASS: two load-time hunks, 20 exact frame pairs checked, 5 unchanged Ghost pairs, 26/26 art locks.')
print({name:value for name,value in receipt.items() if name not in ('managed','timingMS')})
