"""Clearances against emitted triangles and real lower/upper gun, lookout and helm orders."""
from study import *
from collections import Counter
from types import SimpleNamespace
import gzip
from clearance import unit
sys.path.insert(0,str(ROOT/'Tools/Anchors'))
from geometry import Surface, Mesh
import audit


def view(a):
    return np.ascontiguousarray(a).reshape(-1,9).view(np.dtype((np.void,36))).ravel()


def added(before,after):
    sub=[]; tubes=[]
    for a,b in zip(before,after,strict=True):
        assert a[:3]==b[:3]
        if all(np.array_equal(i,j) for i,j in zip(a[3:],b[3:])): continue
        assert b[1].endswith(('_inset','_iron','_brass','_laminate')),b[1]
        assert b[0] in (*GROUPS,'Bow','Hull','Stern')
        at=a[3][a[-1]]; bt=b[3][b[-1]]
        keep=~np.isin(view(bt),view(at))
        if not keep.any(): continue
        f=b[-1][keep]
        sub.append(Mesh(b[0],b[1],b[3].astype(float),b[4],b[5],f))
        tubes.extend([(b[0],b[1],*t) for t in sweeps((*b[:-1],f))])
    result=Surface(sub)
    result.lower=result.lo.min(1); result.upper=result.hi.max(1)
    result.tubes=tubes
    return result


def soft_clearance(rows,delta):
    # Every vertex in each ring, each cap and every linear side triangle is
    # contained in the swept capsule. Cull faces only outside the search radius.
    canvas=cloth(rows)
    minima=[]; total=0
    for name,tri in canvas.items():
        low=tri.min(1); high=tri.max(1); best=.5; closest=None
        for group,obj,centres,radii,faces in delta.tubes:
            for a,b,r0,r1 in zip(centres,centres[1:],radii,radii[1:]):
                r=max(r0,r1); dist=best+r
                mask=((high>=np.minimum(a,b)-dist)&(low<=np.maximum(a,b)+dist)).all(1)
                if mask.any():
                    value=distance(tri[mask],a,b)-r
                    if value<best:
                        best=value; closest=dict(mesh=obj,from_m=a.round(3).tolist(),to_m=b.round(3).tolist())
        minima.append(dict(curtain=name,bound_m=round(float(best),6),nearest=closest))
    return sorted(minima,key=lambda m:m['bound_m'])


def walk(key,delta):
    t=delta.triangles
    def touched(r):
        planes=[(np.array([s,0,.161]),3.35+7*.161+r*np.hypot(1,.161)) for s in (-1,1)]
        return intersects_prism(t,[-3.35-r,2,-9.2-r],[3.35+r,4.25,15.4+r],planes)
    lo,hi=0.,2.
    for _ in range(19):
        mid=(lo+hi)*.5
        if touched(mid): hi=mid
        else: lo=mid
    deck=ANCHORS[key]['deck']; touched_posts=[]
    for post in [deck['helm'],deck['spawn'],deck['boarding'],*deck['lookouts']]:
        for p in (post['seat'],post['center']):
            if intersects_prism(t,np.add(p,[-.51,0,-.51]),np.add(p,[.51,2.1,.51])):
                touched_posts.append(p)
    return dict(walk_margin_m=round(lo,5),post_contacts=touched_posts)


def shots(key,delta,orders):
    model=ANCHORS[key]
    rays=[]
    for station in [*model['guns'],model['lance']]:
        a=station['center']; b=a+510*unit(station['direction'])
        reserve=max(.165,max(station['size'])/2) if 'size' in station else .275
        rays.append(distance(delta.triangles,a,b)-reserve)
    counts=Counter(); fails=[]
    for j,r in enumerate(orders):
        if r['design']!=int(key) or 'own' not in r: continue
        p=np.array(r['own']); counts[r['room']]+=1
        hit=audit.first(delta,p); launch,core=audit.width(delta,p,r)
        if hit or launch or core is not None:
            fails.append(dict(order=j,room=r['room'],slot=r['slot'],label=r['label'],kind=r['kind'],dial=r['dial'],body=hit,
                              launch=bool(launch),wide_tick=core))
    return dict(counts=dict(counts),origin_clearance_m=round(float(min(rays)),6),contacts=fails)


def run(far=False):
    orders=json.loads(gzip.decompress((OUT/'traces.json.gz').read_bytes()))
    report={}
    for key in ANCHORS:
        old=parts_at(ROOT,key,far); new=parts_at(LAB,key,far)
        data={}; report[key]=data
        for label,before,after in [('candidate',old,new),('control',new,old)]:
            delta=added(before,after)
            record=dict(changed_triangles=len(delta.triangles),tubes=len(delta.tubes),**walk(key,delta),**shots(key,delta,orders))
            if label=='candidate': record['canvas']=soft_clearance(new,delta)
            data[label]=record
            cols=[key,label,record['changed_triangles'],record['tubes'],record['walk_margin_m'],record['post_contacts'],record['origin_clearance_m'],record['counts'],
                  Counter((v['room'],v['slot'],bool(v['body']),v['launch'],v['wide_tick'] is not None) for v in record['contacts'])]
            print(*cols,record.get('canvas',[])[:1],flush=True)
    tag='far' if far else 'near'
    (OUT/f'safety-{tag}.json').write_text(json.dumps(report,indent=1,allow_nan=False)+'\n')
    for key,r in report.items():
        c=r['candidate']
        assert c['walk_margin_m']>=.51 and not c['post_contacts'],key
        assert not c['contacts'] and c['origin_clearance_m']>0,key
        assert c['canvas'][0]['bound_m']>(.01 if far else .18),key


if __name__=='__main__':
    run('--far' in sys.argv)
