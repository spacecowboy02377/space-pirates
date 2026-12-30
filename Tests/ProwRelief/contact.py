"""Conservative production shot and self-clearance replay against ONLY the added relief."""
from collections import Counter
import gzip, json, sys
import numpy as np
from check import added, clearance as C, fresh, OUT, INPUT, emit, sha

# Match the two solid packet reservations in Tests/CrestSafety/audit.py, in metres.
CORES=((.165,1.),(.165,2.),(.09,1.),(.165,7.5),(.275,7.5))
SLIM=((.16,1.),(.16,2.),(.08,1.),(.16,8.),(.265,8.))

def rows(which):
    with gzip.open(OUT/'trace'/(which+'.jsonl.gz'),'rb') as f:
        for line in f:
            r=json.loads(line);assert r['design']==24
            if 'own' in r:
                assert (r['hit'] is not None) == (r['receipt']=='impact') and len(r['own'])==len(r['rival'])
                assert np.linalg.norm(np.subtract(r['mount'],r['own'][0]))<.001
                if r['hit']:
                    assert np.linalg.norm(np.subtract(r['hit']['at'],r['rival'][-1]))<.001
            yield r

def local(s,low,high):
    a=(s.hi[0]>=low[0])&(s.lo[0]<=high[0])
    for j in [1,2]: a&=(s.hi[j]>=low[j])&(s.lo[j]<=high[j])
    return s.triangles[a]

def segments(s,p,r):
    low=np.minimum(p[1:],p[:-1])-r; high=np.maximum(p[1:],p[:-1])+r
    return np.flatnonzero(((low<=s.high)&(high>=s.low)).all(axis=1))

def first(s,p):
    for i in segments(s,p,0.):
        v=p[i+1]-p[i];length=np.linalg.norm(v)
        if not length:continue
        d,name=s.first(p[i],v/length,length)
        if name:return (int(i),float(d),name,(p[i]+v*d/length).tolist())

def width(s,p,r):
    for i in segments(s,p,r):
        a,b=p[i:i+2]; tri=local(s,np.minimum(a,b)-r,np.maximum(a,b)+r)
        if len(tri) and C.distance(tri,a,b)<=r:return int(i)

def packet(s,p,row):
    axis=C.unit(np.array(row['launch'])-p[0]);k=row['kind']
    ext=abs(axis)*SLIM[k][1]+CORES[k][0]
    if not ((p[0]+ext>=s.low)&(p[0]-ext<=s.high)).all():return False
    tri=local(s,p[0]-ext,p[0]+ext)
    return len(tri)>0 and any(C.packet_contact(tri,p[0],axis,*shape[k]) for shape in (SLIM,CORES))

def contacts(stock,kit):
    for s in (stock,kit):s.low=s.lo.min(1);s.high=s.hi.max(1)
    model=json.loads((INPUT/'Art/Anchors/fleet.json').read_bytes())['24']
    labels=Counter();stats=Counter();fail=[];sample=[]
    for i,r in enumerate(rows('ordinary')):
        labels[r['label']]+=1
        if 'own' not in r:continue
        expect=model['lance']['center'] if r['room']=='Helm' else (model['guns'][r['slot']]['center'] if r['room']=='Gun' else model['deck']['lookouts'][r['slot']]['seat'])
        assert np.allclose(expect,r['mount'],atol=2.e-6,rtol=0)
        stats['shots']+=1;stats[r['receipt']]+=1
        if r['hit'] and r['hit']['patch']:
            assert r['hit']['patch']['restored'];stats['repairs']+=1
        for key in ['own','rival']:
            p=np.array(r[key]);hit=first(kit,p);tick=width(kit,p,CORES[r['kind']][0]);launch=key=='own' and packet(kit,p,r)
            stats[key+'_centres']+=int(bool(hit));stats[key+'_swept']+=int(tick is not None);stats[key+'_ticks']+=len(p)-1
            if key=='own':stats['launch']+=int(launch)
            if hit or tick is not None or launch:fail.append([i,r['label'],key,hit,tick,launch])
    assert stats['shots']==2218 and labels['cross_Bow']==448 and labels['deck']==2 and labels['refused']==80
    totals=Counter(grazing_misses=0,novel_grazing_misses=0);per={v:Counter() for v in [0,-38,38]}; areas=Counter();danger=[]
    for i,r in enumerate(rows('held')):
        side=[0,-38,38][i//(64*48)];per[side]['shots']+=1;per[side][r['receipt']]+=1
        p=np.array(r['rival']);hit=first(kit,p)
        if hit:
            original=first(stock,p);on_top=not original or hit[:2]<original[:2]
            per[side]['surface']+=1
            if on_top:
                per[side]['first']+=1
                if not r['hit']:danger.append([i,side,r['goal'],hit])
                else:
                    areas[r['hit']['area']]+=1
                    if side not in [m['side'] for m in sample]:sample.append(dict(side=side,shot=i,goal=r['goal'],entry=hit,receipt=r['receipt'],wound=r['hit']))
        # Check for core-only contacts without a wound, not just centreline misses.
        if not r['hit'] and width(kit,p,CORES[r['kind']][0]) is not None:
            per[side]['grazing_misses']+=1
            if width(stock,p,CORES[r['kind']][0]) is None:per[side]['novel_grazing_misses']+=1
    for c in per.values():assert c['shots']==64*48;totals.update(c)
    assert totals['shots']==9216 and totals['impact']==5660 and totals['first'] and totals['first']==sum(areas.values())+len(danger)
    return dict(source={f:sha((OUT/'trace'/(f+'.jsonl.gz')).read_bytes()) for f in ['ordinary','held']},ordinary=stats,labels=labels,ordinary_contacts=fail,held=totals,by_station=per,areas=areas,first_without_impact=danger,witness=sample)

if __name__=='__main__':
    target=fresh(sys.argv[1]);stock,kit,_,_=added(target);report=contacts(stock,kit)
    print(json.dumps({k:v[:3] if isinstance(v,list) else v for k,v in report.items() if k!='witness'},indent=1))
    if '--record' in sys.argv:emit(target/'contacts.json',json.dumps(report,indent=2).encode())
    assert not report['ordinary_contacts'] and not report['first_without_impact'] and not report['held']['novel_grazing_misses']
