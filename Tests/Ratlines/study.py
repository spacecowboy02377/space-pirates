"""Measure actual tube centres, contacts, and uncut canvas on both sides. No asset writes."""
from pathlib import Path
import os
import sys
import json

for key in ('OPENBLAS_NUM_THREADS','OMP_NUM_THREADS','MKL_NUM_THREADS'):
    os.environ[key] = '1'
sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'Evidence/Ratlines'
LAB = OUT/'bench'
for folder in ('Tools/ShipLOD','Tests/CrestSafety','Art/Shipyard'):
    sys.path.insert(0, str(ROOT/folder))
import numpy as np
from exchange import parse_fleet
from fleet import pieces
from clearance import distance, intersects_prism
from forge import NAMES, Yard
from hull import Hull

ANCHORS = json.loads((ROOT/'Art/Anchors/fleet.json').read_bytes())
GROUPS = ('ForeSail','AftSail')


def parts_at(root,key,far=False):
    folder = root/('Art/ShipLOD/Fleet' if far else 'Unity/Assets/Resources/Fleet')
    return parse_fleet((folder/(key+'.bytes')).read_bytes())[1]


def sweeps(row):
    for span,f in pieces(row[-1]):
        n = int(f[0].max())-1
        p = row[3][span].astype(float)
        if n<4 or len(p)%n or len(f)<6 or np.all(f[:,0]==0) or np.linalg.norm(p[0]-p[n-1])>1.e-5:
            continue
        circles=p.reshape(-1,n,3)[:,:-1]
        c = circles.mean(1)
        yield c, np.linalg.norm(circles-c[:,None],axis=-1).max(1), p[f]


def ladders(rows):
    for group in GROUPS:
        wires=[]
        for row in rows:
            if row[0]==group and row[1] in (group+'_iron',group+'_laminate'):
                wires.extend((c,r,t) for c,r,t in sweeps(row) if c[0,1]<4 and c[-1,1]>12
                             and abs(c[0,0])>2.6 and .18<abs(c[-1,0])<1.4 and len(c)<=4)
        for s in (-1,1):
            bank=sorted([w for w in wires if w[0][0,0]*s>0],key=lambda w:w[0][0,2])
            assert 3<=len(bank)<=5,(group,s,len(bank))
            yield group,s,bank


def cloth(rows):
    return {r[1]:r[3][r[-1]].astype(float) for r in rows if r[1].startswith('Curtain_')}


def crop(tri,a,b,pad):
    return tri[((tri.max(1)>=np.minimum(a,b)-pad)&(tri.min(1)<=np.maximum(a,b)+pad)).all(1)]


def gap(tri,a,b,pad=.35):
    subset=crop(tri,a,b,pad)
    return min(pad,distance(subset,a,b)) if len(subset) else pad


def platform(key,group):
    return np.array(next(p['center'] for p in ANCHORS[key]['deck']['platforms'] if p['group']==group))


def rail_root(z):
    return 'Bow' if z>7 else 'Stern' if z< -7 else 'Hull'


def survey(root,key,far=False):
    rows=parts_at(root,key,far)
    curtains=cloth(rows)
    hull={group:np.concatenate([r[3][r[-1]] for r in rows if r[0]==group]).astype(float) for group in ('Bow','Hull','Stern')}
    report=[]
    for group,s,bank in ladders(rows):
        p=platform(key,group)
        basket=next(t for row in rows if row[0]==group and row[1] in (group+'_iron',group+'_laminate')
                    for c,r,t in sweeps(row) if np.linalg.norm(c[-1]-p)<.001 and r.max()>1)
        for i,(c,r,t) in enumerate(bank):
            a,b=c[0],c[-1]
            closest=min((min(gap(tri,x,y,.45)-max(rx,ry) for x,y,rx,ry in zip(c,c[1:],r,r[1:])),name) for name,tri in curtains.items())
            rail=rail_root(a[2]); near=hull[rail]
            # Endpoint must meet actual structure, not just an idealized hull boundary.
            heel=gap(near,a,a+.018*(b-a),r[0]+.5)-r[0]
            head=gap(basket,c[-2],b,.5)-max(r[-2:])
            report.append(dict(bank=group,side=s,index=i,foot=a.round(4).tolist(),top=b.round(4).tolist(),rail=rail,
                               foot_gap=round(float(heel),5),head_gap=round(float(head),5),
                               cloth_gap=round(float(closest[0]),5),cloth=closest[1]))
    return report


def main():
    before='--before' in sys.argv
    far='--far' in sys.argv
    root=ROOT if before else LAB
    OUT.mkdir(parents=True,exist_ok=True)
    results={f'{i:02}':survey(root,f'{i:02}',far) for i in NAMES}
    tag=('before' if before else 'after')+('-far' if far else '')
    (OUT/f'{tag}-fittings.json').write_text(json.dumps(results,indent=1)+'\n')
    for key,rows in results.items():
        print(key,'x/z of lookout',ANCHORS[key]['deck']['lookouts'][2]['center'])
        for g in GROUPS:
            for side in (-1,1):
                a=[x for x in rows if x['bank']==g and x['side']==side]
                print(g,side,'foot-z', [r['foot'][2] for r in a], 'worst gap to hull/head',*[max(r[k] for r in a) for k in ('foot_gap','head_gap')], 'cloth', [r['cloth_gap'] for r in a], min(a,key=lambda r:r['cloth_gap'])['cloth'])
    all_rows=sum(results.values(),[])
    fail=[{'bank':r['bank'],'side':r['side'],'index':r['index']} for r in all_rows if r['foot_gap']>0 or r['head_gap']>0]
    print('Missed hull by rope radius',sum(x['foot_gap']>0 for x in all_rows),'missed platform',sum(x['head_gap']>0 for x in all_rows))
    assert not fail, f'{len(fail)}/{len(all_rows)} load-bearing cores miss the rail or top'


if __name__=='__main__':
    main()
