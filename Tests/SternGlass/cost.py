"""Validate every timer query and report order sensitivity, including the bad windows."""
from pathlib import Path
import json,collections,numpy as np
ROOT=Path(__file__).resolve().parents[2];RUN=ROOT/'Evidence/SternGlass/Proof'
get=lambda name:json.loads((RUN/(name+'.json')).read_bytes())
a,b=get('before'),get('after');view=a['views']['10-low'];budget=view['budget']
reference=[arm['inventory']['10/Stern_window'] for arm in (a,b)]
run,repeat,balanced=[get(n) for n in ('timing','timing-repeat','timing-balanced')]
for p in (repeat,balanced):
    assert p['provenance']['gpu']==b['provenance']['gpu'] and p['provenance']['bundle']==b['provenance']['bundle']
    assert p['provenance']['assets']==b['provenance']['assets']
def stats(a):
    a=np.asarray(a)/1e6
    return {'n':len(a),'p50':float(np.median(a)),'p95':float(np.quantile(a,.95,method='inverted_cdf'))}
def summary(rows,code):
    for row in rows:
        for k in code:
            assert row[k]['ns']>0 and row[k]['calls']==budget['calls'] and row[k]['triangles']==budget['triangles']
    x,y=([row[k]['ns'] for row in rows] for k in code)
    return {'before':stats(x),'after':stats(y),'paired':stats(np.subtract(y,x))}
chains=[run,*repeat['windows']];assert len(chains)==5 and all(v['settings']==reference for v in chains)
result={'initial':{},'balanced':{},'budget':budget};assert balanced['settings']==reference
for label in ('AA','AB'):
    rows=[p for capture in chains for p in capture['sets'][label]];assert len(rows)==160
    result['initial'][label]={k:summary([r for r in rows if k=='all' or r['order']==k],'AB') for k in ['all','AB','BA']}
rows=balanced['rows'];assert len(rows)==96
positions=[collections.Counter(r['order'][i] for r in rows) for i in range(4)]
assert all(c==collections.Counter(dict.fromkeys('ABCD',24)) for c in positions)
pre=collections.Counter(r['order'][i:i+2] for r in rows for i in range(3));assert len(pre)==12 and set(pre.values())=={24}
for tag,code in [('AA','CD'),('AB','AB')]:
    result['balanced'][tag]=summary(rows,code)
    # Complete Latin squares as block units, never split an order quartet.
    times=np.array([row[code[1]]['ns']-row[code[0]]['ns'] for row in rows]).reshape(-1,4)/1e6
    sample=np.random.default_rng(22).integers(len(times),size=(10000,len(times)))
    result['balanced'][tag]['pairedMedianBlockBootstrap95']=np.quantile(np.median(times[sample].reshape(10000,-1),axis=1),[.025,.975]).tolist()
print(json.dumps(result,indent=2));(RUN/'cost.json').write_text(json.dumps(result,indent=2)+'\n')
