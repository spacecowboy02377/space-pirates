"""Independent grid-free native check; use retained faces from real captures only.
Run at game root with python -B Evidence/FarTearsFinal/analytic.py.
"""
from pathlib import Path
import json,sys
import numpy as np
out=Path(__file__).resolve().parent
sys.path.insert(0,str(out.parents[1]/'Tests/FarTears'))
from atlas import islands, cross


def twice_area(a,b):
    # Intersect two CCW triangles in their registered UV island. Clip a to
    # the left of each edge of b. Return twice the unsigned area.
    pts=a
    for i in range(3):
        x,y=b[i-1];dx,dy=b[i][0]-x,b[i][1]-y
        q=[]
        px,py=pts[-1];old=dx*(py-y)-dy*(px-x)
        for u,v in pts:
            side=dx*(v-y)-dy*(u-x)
            if (old<0)!=(side<0):
                t=old/(old-side)
                q.append((px+t*(u-px),py+t*(v-py)))
            if side>=0:q.append((u,v))
            px,py,old=u,v,side
        if len(q)<3:return 0.
        pts=q
    return abs(sum(pts[i-1][0]*p[1]-pts[i-1][1]*p[0] for i,p in enumerate(pts)))


class Surface:
    def __init__(self,panel):
        faces=np.array(panel['f']).reshape(-1,3)
        points,uv=(np.float32(panel[k]).astype(float) for k in ('p','uv'))
        a,b,c=uv[faces].transpose(1,0,2)
        det=cross(b-a,c-a)
        pos=np.flatnonzero(det>0);neg=np.flatnonzero(det<0)
        self.indices=np.stack((pos,neg))
        f=faces[pos]
        assert np.array_equal(points[f],points[faces[neg][:,[0,2,1]]])
        assert np.array_equal(uv[f],uv[faces[neg][:,[0,2,1]]])
        self.uv=uv[f];self.islands=islands(f,uv)
        self.doubled=det[pos]
        a,b,c=points[f].transpose(1,0,2)
        self.area=np.linalg.norm(np.cross(b-a,c-a),axis=1)/2
    def removed(self,faces):
        mask=np.zeros(self.indices.size,dtype=bool);mask[faces]=True
        return [np.flatnonzero(m) for m in mask[self.indices]]


def transfer(a,b):
    assert a.islands.keys()==b.islands.keys()
    both=np.zeros((len(a.uv),len(b.uv)))
    la,ha=a.uv.min(1),a.uv.max(1)
    lb,hb=b.uv.min(1),b.uv.max(1)
    pa,pb=a.uv.tolist(),b.uv.tolist()
    for key,idx in a.islands.items():
        dest=b.islands[key]
        for i in idx:
            candidates=(lb[dest,0]<ha[i,0])&(hb[dest,0]>la[i,0])&(lb[dest,1]<ha[i,1])&(hb[dest,1]>la[i,1])
            for j in dest[candidates]:both[i,j]=twice_area(pa[i],pb[j])
    # Every clean face in BOTH tessellations must be fully reconstructed.
    assert np.allclose(both.sum(axis=1),a.doubled,rtol=1e-10,atol=1e-13)
    assert np.allclose(both.sum(axis=0),b.doubled,rtol=1e-10,atol=1e-13)
    return both*np.minimum((a.area/a.doubled)[:,None],(b.area/b.doubled)[None,:])


def score(code,labels):
    captures={name:[json.loads((folder/f'{code}-{tier}-scf.json').read_bytes()) for tier in ('near','far')] for name,folder in labels.items()}
    a,b=captures['final']
    pairs={}
    for n,p in enumerate(a['panels']):
        q=next(x for x in b['panels'] if x['name']==p['name'])
        x=Surface(p);y=Surface(q)
        pairs[p['name']]=(x,y,transfer(x,y))
    for label,(n,f) in captures.items():
        assert n['panels']==a['panels'] and f['panels']==b['panels']
        assert n['cuts'].keys()==f['cuts'].keys()==a['cuts'].keys()
        for key,cut in n['cuts'].items():
            lhs,rhs=cut['removed'],f['cuts'][key]['removed']
            common=total=0.
            for name in lhs.keys()|rhs.keys():
                x,y,weight=pairs[name]
                for i,j in zip(x.removed(lhs.get(name,[])),y.removed(rhs.get(name,[]))):
                    total+=x.area[i].sum()+y.area[j].sum()
                    common+=weight[np.ix_(i,j)].sum()
            yield label,key,float(common/(total-common))


if __name__=='__main__':
    tri=[(0.,0.),(1.,0.),(0.,1.)]
    assert twice_area(tri,tri)==1. and twice_area(tri,[(.5,0),(1.5,0),(.5,1)])==.25
    assert twice_area(tri,[(1,0),(1,1),(0,1)])==0.
    labels={'landed':out/'landed','final':out/'final'}
    results={name:{} for name in labels}
    for code in ('02','05','10','24'):
        for name,key,iou in score(code,labels):results[name][key]=iou
    for name,rows in results.items():
        assert len(rows)==2978
        print(name,len(rows),'below half',sum(i<.5 for i in rows.values()),'min',min((v,k) for k,v in rows.items()),'median',np.median(list(rows.values())))
    (out/'analytic-iou.json').write_text(json.dumps(results,indent=2))
    assert min(results['final'].values())>=.5
